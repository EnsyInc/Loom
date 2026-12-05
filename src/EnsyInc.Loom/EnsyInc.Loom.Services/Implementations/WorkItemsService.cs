using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class WorkItemsService(
    IWorkItemRepo workItemRepo,
    IWorkItemFieldRepo fieldValueRepo,
    IProjectRepo projectRepo,
    IProjectWorkItemTypeRepo projectTypeRepo,
    ITplWorkItemRepo typeRepo,
    ITplWorkItemStatusRepo statusRepo,
    ITplWorkItemFieldRepo tplFieldRepo,
    ITplWorkItemFieldOptionRepo tplFieldOptionRepo,
    IStatusTransitionRepo transitionRepo,
    IUserRepo userRepo,
    IWorkItemRelRepo relRepo,
    IWorkItemRelTypeRepo relTypeRepo,
    ISprintRepo sprintRepo,
    IUnitOfWork unitOfWork,
    WorkItemHistoryWriter historyWriter,
    SprintMembershipWriter membershipWriter,
    ProjectAccess projectAccess) : IWorkItemsService
{
    public async Task<Result<IEnumerable<WorkItem>>> ListWorkItems(Caller caller, Guid? projectId, Guid? statusId, Guid? assignedToId, Guid? typeId, Guid? sprintId, bool? backlog, CancellationToken ct)
    {
        var visibility = await projectAccess.GetVisibleProjects(caller, ct);
        if (visibility.HasError)
        {
            return Result.FromError<IEnumerable<WorkItem>>(visibility.Error);
        }

        // A site admin sees every live project. Items of a deleted project are left live (deleting a project doesn't
        // cascade to them) but count as gone; anyone else lost their membership of it with the project.
        var visibleIds = visibility.Data.ProjectIds;
        if (visibility.Data.IsUnrestricted)
        {
            var liveProjects = await projectRepo.GetAll(ct);
            if (liveProjects.HasError)
            {
                return Result.FromError<IEnumerable<WorkItem>>(new UnexpectedError());
            }

            visibleIds = liveProjects.Data.Select(p => p.Id).ToHashSet();
        }

        var items = await workItemRepo.GetManyByExpression(w =>
            visibleIds.Contains(w.ProjectId) &&
            (projectId == null || w.ProjectId == projectId) &&
            (statusId == null || w.StatusId == statusId) &&
            (assignedToId == null || w.AssignedToId == assignedToId) &&
            (typeId == null || w.TypeId == typeId) &&
            (sprintId == null || w.SprintId == sprintId) &&
            (backlog == null || (backlog == true ? w.SprintId == null : w.SprintId != null)), ct);

        if (items.HasError)
        {
            return Result.FromError<IEnumerable<WorkItem>>(new UnexpectedError());
        }

        var statusIds = items.Data.Select(w => w.StatusId).ToHashSet();
        var statuses = await statusRepo.GetManyByExpression(s => statusIds.Contains(s.Id), ct);
        if (statuses.HasError)
        {
            return Result.FromError<IEnumerable<WorkItem>>(new UnexpectedError());
        }

        var statusById = statuses.Data.ToDictionary(s => s.Id);

        // Default order matches how the design doc orders boards/statuses: by category, then name.
        var ordered = items.Data
            .OrderBy(w => statusById[w.StatusId].Category)
            .ThenBy(w => statusById[w.StatusId].Name, StringComparer.Ordinal)
            .Select(e => e.ToCoreModel());

        return Result.Ok(ordered);
    }

    public Task<Result<WorkItem>> GetWorkItem(Caller caller, Guid id, CancellationToken ct)
        => GetWorkItemRequiring(caller, id, ProjectRole.Viewer, ct);

    public async Task<Result<WorkItem>> CreateWorkItem(Caller caller, WorkItem item, IEnumerable<WorkItemField> fieldValues, CancellationToken ct)
    {
        var values = fieldValues.ToList();

        var projectResult = await projectRepo.GetById(item.ProjectId, ct);
        if (projectResult.HasError)
        {
            return projectResult.Error switch
            {
                EntityNotFoundError<ProjectEntity> => Result.FromError<WorkItem>(new ProjectNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
        }

        var access = await projectAccess.RequireContribute(caller, item.ProjectId, ct);
        if (access.HasError)
        {
            return Result.FromError<WorkItem>(access.Error);
        }

        var optedIn = await projectTypeRepo.GetManyByExpression(l => l.ProjectId == item.ProjectId && l.TypeId == item.TypeId, ct);
        if (optedIn.HasError)
        {
            return Result.FromError<WorkItem>(new UnexpectedError());
        }

        if (!optedIn.Data.Any())
        {
            return Result.FromError<WorkItem>(new TypeNotOptedIntoProjectError());
        }

        var typeResult = await typeRepo.GetById(item.TypeId, ct);
        if (typeResult.HasError)
        {
            return typeResult.Error switch
            {
                EntityNotFoundError<TplWorkItemEntity> => Result.FromError<WorkItem>(new TplWorkItemNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
        }

        if (typeResult.Data.InitialStatusId is null)
        {
            return Result.FromError<WorkItem>(new TypeHasNoInitialStatusError());
        }

        if (item.AssignedToId is not null)
        {
            var assigneeCheck = await CheckUserExists(item.AssignedToId.Value, ct);
            if (assigneeCheck.HasError)
            {
                return Result.FromError<WorkItem>(assigneeCheck.Error);
            }
        }

        WorkItemEntity? parent = null;
        if (item.ParentId is not null)
        {
            var parentResult = await GetParent(caller, item.ProjectId, item.ParentId.Value, ct);
            if (parentResult.HasError)
            {
                return Result.FromError<WorkItem>(parentResult.Error);
            }

            parent = parentResult.Data;
        }

        var creatorCheck = await CheckUserExists(item.CreatedById, ct);
        if (creatorCheck.HasError)
        {
            return Result.FromError<WorkItem>(creatorCheck.Error);
        }

        var fieldValidation = await ValidateFieldValues(item.TypeId, values, ct);
        if (fieldValidation.HasError)
        {
            return Result.FromError<WorkItem>(fieldValidation.Error);
        }

        var initialStatusId = typeResult.Data.InitialStatusId.Value;

        var createdChanges = await BuildCreatedChanges(item, projectResult.Data.Key, parent, initialStatusId, values, ct);
        if (createdChanges.HasError)
        {
            return Result.FromError<WorkItem>(createdChanges.Error);
        }

        WorkItemEntity? insertedEntity = null;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var incrementResult = await projectRepo.Update(item.ProjectId, updates => updates.AddUpdate(p => p.NextItemNumber, p => p.NextItemNumber + 1), ct);
            if (incrementResult.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            var reloadedProject = await projectRepo.GetById(item.ProjectId, ct);
            if (reloadedProject.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            var toInsert = item with { StatusId = initialStatusId, Number = reloadedProject.Data.NextItemNumber - 1 };
            var insertResult = await workItemRepo.Insert(toInsert.ToEntityModel(), ct);
            if (insertResult.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            insertedEntity = insertResult.Data;

            if (values.Count > 0)
            {
                // Insert, not InsertAtomic: the latter opens its own transaction, which can't nest
                // inside the one RunInTransaction already has open on this connection. Atomicity here
                // instead comes from the outer transaction rolling back the whole operation on error.
                var fieldEntities = values.Select(v => (v with { WorkItemId = insertedEntity.Id }).ToEntityModel());
                var fieldsInsertResult = await fieldValueRepo.Insert(fieldEntities, ct);
                if (fieldsInsertResult.HasError)
                {
                    return Result.FromError(new UnexpectedError());
                }
            }

            return await historyWriter.Record(insertedEntity.Id, caller.UserId, WorkItemRevisionKind.Created, createdChanges.Data, ct);
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItem>(transactionResult.Error)
            : Result.Ok(insertedEntity!.ToCoreModel());
    }

    public async Task<Result<WorkItem>> UpdateWorkItem(Caller caller, Guid id, string title, string? description, decimal? points, Guid? assignedToId, CancellationToken ct)
    {
        var existing = await GetWorkItemRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItem>(existing.Error);
        }

        if (assignedToId is not null)
        {
            var assigneeCheck = await CheckUserExists(assignedToId.Value, ct);
            if (assigneeCheck.HasError)
            {
                return Result.FromError<WorkItem>(assigneeCheck.Error);
            }
        }

        var changes = await BuildUpdatedChanges(existing.Data, title, description, points, assignedToId, ct);
        if (changes.HasError)
        {
            return Result.FromError<WorkItem>(changes.Error);
        }

        // The update runs even when nothing changed (it still bumps UpdatedAt); only the revision is skipped.
        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var updateResult = await workItemRepo.Update(id, updates =>
            {
                updates.AddUpdate(w => w.Title, _ => title);
                updates.AddUpdate(w => w.Description, _ => description);
                updates.AddUpdate(w => w.Points, _ => points);
                updates.AddUpdate(w => w.AssignedToId, _ => assignedToId);
            }, ct);

            if (updateResult.HasError)
            {
                return MapItemUpdateError(updateResult.Error);
            }

            return await historyWriter.Record(id, caller.UserId, WorkItemRevisionKind.Updated, changes.Data, ct);
        }, ct);

        if (transactionResult.HasError)
        {
            return Result.FromError<WorkItem>(transactionResult.Error);
        }

        return Result.Ok(existing.Data with
        {
            Title = title,
            Description = description,
            Points = points,
            AssignedToId = assignedToId,
            UpdatedAt = DateTime.UtcNow,
        });
    }

    public async Task<Result<WorkItem>> TransitionStatus(Caller caller, Guid id, Guid newStatusId, CancellationToken ct)
    {
        var existing = await GetWorkItemRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItem>(existing.Error);
        }

        var transitionExists = await transitionRepo.GetManyByExpression(
            t => t.TypeId == existing.Data.TypeId && t.FromStatusId == existing.Data.StatusId && t.ToStatusId == newStatusId, ct);
        if (transitionExists.HasError)
        {
            return Result.FromError<WorkItem>(new UnexpectedError());
        }

        if (!transitionExists.Data.Any())
        {
            return Result.FromError<WorkItem>(new InvalidStatusTransitionError());
        }

        var changes = new List<RevisionChange>();
        var oldStatusId = existing.Data.StatusId;
        if (oldStatusId != newStatusId)
        {
            var statusNames = await LoadStatusNames([oldStatusId, newStatusId], ct);
            if (statusNames.HasError)
            {
                return Result.FromError<WorkItem>(statusNames.Error);
            }

            changes.Add(new RevisionChange(
                WorkItemRevisionProperty.Status,
                oldStatusId,
                RevisionSnapshots.Lookup(statusNames.Data, oldStatusId),
                newStatusId,
                RevisionSnapshots.Lookup(statusNames.Data, newStatusId)));
        }

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var updateResult = await workItemRepo.Update(id, updates => updates.AddUpdate(w => w.StatusId, _ => newStatusId), ct);
            if (updateResult.HasError)
            {
                return MapItemUpdateError(updateResult.Error);
            }

            return await historyWriter.Record(id, caller.UserId, WorkItemRevisionKind.Updated, changes, ct);
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItem>(transactionResult.Error)
            : Result.Ok(existing.Data with { StatusId = newStatusId, UpdatedAt = DateTime.UtcNow });
    }

    public async Task<Result<WorkItem>> SetParent(Caller caller, Guid id, Guid? parentId, CancellationToken ct)
    {
        var existing = await GetWorkItemRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItem>(existing.Error);
        }

        if (parentId is null)
        {
            return await ApplyParentUpdate(existing.Data, null, caller.UserId, ct);
        }

        if (parentId == id)
        {
            return Result.FromError<WorkItem>(new WorkItemCannotBeItsOwnParentError());
        }

        var parentResult = await GetParent(caller, existing.Data.ProjectId, parentId.Value, ct);
        if (parentResult.HasError)
        {
            return Result.FromError<WorkItem>(parentResult.Error);
        }

        var cycleCheck = await WouldCreateCycle(id, parentId.Value, ct);
        if (cycleCheck.HasError)
        {
            return Result.FromError<WorkItem>(cycleCheck.Error);
        }

        if (cycleCheck.Data)
        {
            return Result.FromError<WorkItem>(new ParentCycleDetectedError());
        }

        return await ApplyParentUpdate(existing.Data, parentResult.Data, caller.UserId, ct);
    }

    public async Task<Result<WorkItem>> SetSprint(Caller caller, Guid id, Guid? sprintId, CancellationToken ct)
    {
        var existing = await GetWorkItemRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItem>(existing.Error);
        }

        if (sprintId is not null)
        {
            var sprintResult = await sprintRepo.GetById(sprintId.Value, ct);
            if (sprintResult.HasError)
            {
                return sprintResult.Error switch
                {
                    EntityNotFoundError<SprintEntity> => Result.FromError<WorkItem>(new SprintNotFoundError()),
                    _ => Result.FromError<WorkItem>(new UnexpectedError()),
                };
            }

            if (sprintResult.Data.ProjectId != existing.Data.ProjectId)
            {
                // A sprint in a project the caller can't see doesn't exist to them.
                var sprintAccess = await projectAccess.RequireView(caller, sprintResult.Data.ProjectId, ct, new SprintNotFoundError());

                return Result.FromError<WorkItem>(sprintAccess.HasError ? sprintAccess.Error : new SprintNotInProjectError());
            }

            if (sprintResult.Data.State == SprintState.Closed)
            {
                return Result.FromError<WorkItem>(new SprintClosedError());
            }
        }

        // Already there: nothing to move, and nothing to record.
        var oldSprintId = existing.Data.SprintId;
        if (oldSprintId == sprintId)
        {
            return Result.Ok(existing.Data);
        }

        var sprintNames = await LoadSprintNames([oldSprintId, sprintId], ct);
        if (sprintNames.HasError)
        {
            return Result.FromError<WorkItem>(sprintNames.Error);
        }

        var change = new RevisionChange(
            WorkItemRevisionProperty.Sprint,
            oldSprintId,
            RevisionSnapshots.Lookup(sprintNames.Data, oldSprintId),
            sprintId,
            RevisionSnapshots.Lookup(sprintNames.Data, sprintId));

        var now = DateTime.UtcNow;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var updateResult = await workItemRepo.Update(id, updates => updates.AddUpdate(w => w.SprintId, _ => sprintId), ct);
            if (updateResult.HasError)
            {
                return MapItemUpdateError(updateResult.Error);
            }

            var closeResult = await membershipWriter.CloseOpenStint(id, now, SprintExitReason.Removed, ct);
            if (closeResult.HasError)
            {
                return closeResult;
            }

            if (sprintId is not null)
            {
                var openResult = await membershipWriter.OpenStint(sprintId.Value, id, now, null, ct);
                if (openResult.HasError)
                {
                    return openResult;
                }
            }

            return await historyWriter.Record(id, caller.UserId, WorkItemRevisionKind.Updated, [change], ct);
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItem>(transactionResult.Error)
            : Result.Ok(existing.Data with { SprintId = sprintId, UpdatedAt = now });
    }

    public async Task<Result> SoftDeleteWorkItem(Caller caller, Guid id, CancellationToken ct)
    {
        // Read up front for its "KEY-N" snapshot, which orphaned children and linked items record.
        // Already gone means there's nothing to delete or record (deletes are idempotent).
        var itemResult = await workItemRepo.GetById(id, ct);
        if (itemResult.HasError)
        {
            return itemResult.Error is EntityNotFoundError<WorkItemEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        // An item in a project the caller can't see is, to them, already gone too.
        var access = await projectAccess.RequireForDelete(caller, itemResult.Data.ProjectId, ProjectRole.Contributor, ct);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        if (!access.Data)
        {
            return Result.Ok();
        }

        var itemKeys = await RevisionSnapshots.LoadItemKeys([itemResult.Data], projectRepo, ct);
        if (itemKeys.HasError)
        {
            return Result.FromError(itemKeys.Error);
        }

        var itemKey = RevisionSnapshots.Lookup(itemKeys.Data, id);

        return await unitOfWork.RunInTransaction(async () =>
        {
            var result = await workItemRepo.SoftDelete(id, ct);

            if (result.HasError)
            {
                // Lost a race with a concurrent delete: already gone, and that delete recorded it.
                return result.Error switch
                {
                    DeleteOperationFailedError => Result.Ok(),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            var deletedRecord = await historyWriter.Record(id, caller.UserId, WorkItemRevisionKind.Deleted, [], ct);
            if (deletedRecord.HasError)
            {
                return deletedRecord;
            }

            // Ends the item's stint in its current sprint, if any. Its sprint id stays as it was.
            var stintResult = await membershipWriter.CloseOpenStint(id, DateTime.UtcNow, SprintExitReason.ItemDeleted, ct);
            if (stintResult.HasError)
            {
                return stintResult;
            }

            // Direct children are orphaned (parentId cleared) rather than blocked or cascade-deleted.
            var orphanResult = await OrphanChildren(id, itemKey, caller.UserId, ct);
            if (orphanResult.HasError)
            {
                return orphanResult;
            }

            // Also removes the item's field values, which are meaningless without it.
            var fieldValuesResult = await fieldValueRepo.SoftDelete(f => f.WorkItemId == id, ct);
            if (fieldValuesResult.HasError && fieldValuesResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            // And its links on either end, so a dangling link can't keep its relationship type
            // permanently blocked from deletion.
            return await RemoveLinks(id, itemKey, caller.UserId, ct);
        }, ct);
    }

    /// <summary>
    /// Loads the item, then checks the caller has at least <paramref name="required"/> in its project. A missing
    /// item and one in a project the caller can't see both fail with <see cref="WorkItemNotFoundError"/>.
    /// </summary>
    private async Task<Result<WorkItem>> GetWorkItemRequiring(Caller caller, Guid id, ProjectRole required, CancellationToken ct)
    {
        var result = await workItemRepo.GetById(id, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError<WorkItem>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
        }

        // Items of a deleted project are left live (deleting a project doesn't cascade to them) but count as gone. Only
        // a site admin can get this far with one: anyone else lost their membership of it with the project.
        if (caller.IsSiteAdmin)
        {
            var project = await projectRepo.GetById(result.Data.ProjectId, ct);
            if (project.HasError)
            {
                return project.Error is EntityNotFoundError<ProjectEntity>
                    ? Result.FromError<WorkItem>(new WorkItemNotFoundError())
                    : Result.FromError<WorkItem>(new UnexpectedError());
            }
        }

        var access = await projectAccess.Require(caller, result.Data.ProjectId, required, ct, new WorkItemNotFoundError());

        return access.HasError
            ? Result.FromError<WorkItem>(access.Error)
            : Result.Ok(result.Data.ToCoreModel());
    }

    /// <summary>
    /// Loads the would-be parent of an item in <paramref name="projectId"/>. It must be in the same project; one in
    /// another project the caller can't see fails with <see cref="WorkItemNotFoundError"/>, as if it didn't exist.
    /// </summary>
    private async Task<Result<WorkItemEntity>> GetParent(Caller caller, Guid projectId, Guid parentId, CancellationToken ct)
    {
        var parentResult = await workItemRepo.GetById(parentId, ct);
        if (parentResult.HasError)
        {
            return parentResult.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError<WorkItemEntity>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItemEntity>(new UnexpectedError()),
            };
        }

        if (parentResult.Data.ProjectId != projectId)
        {
            var parentAccess = await projectAccess.RequireView(caller, parentResult.Data.ProjectId, ct, new WorkItemNotFoundError());

            return Result.FromError<WorkItemEntity>(parentAccess.HasError ? parentAccess.Error : new ParentMustBeInSameProjectError());
        }

        return Result.Ok(parentResult.Data);
    }

    private async Task<Result> OrphanChildren(Guid id, string? itemKey, Guid actorId, CancellationToken ct)
    {
        var children = await workItemRepo.GetManyByExpression(w => w.ParentId == id, ct);
        if (children.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        var parentRemoved = new RevisionChange(WorkItemRevisionProperty.Parent, id, itemKey, null, null);

        foreach (var child in children.Data)
        {
            var orphanResult = await workItemRepo.Update(child.Id, updates => updates.AddUpdate(w => w.ParentId, _ => null), ct);
            if (orphanResult.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            var recordResult = await historyWriter.Record(child.Id, actorId, WorkItemRevisionKind.Updated, [parentRemoved], ct);
            if (recordResult.HasError)
            {
                return recordResult;
            }
        }

        return Result.Ok();
    }

    /// <summary>
    /// Removes every link <paramref name="id"/> is on either end of, recording the removal on each
    /// item at the other end (labeled from that item's side).
    /// </summary>
    private async Task<Result> RemoveLinks(Guid id, string? itemKey, Guid actorId, CancellationToken ct)
    {
        // Read before deleting: soft-deleted links are no longer readable.
        var links = await relRepo.GetManyByExpression(r => r.SourceId == id || r.TargetId == id, ct);
        if (links.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        var linksResult = await relRepo.SoftDelete(r => r.SourceId == id || r.TargetId == id, ct);
        if (linksResult.HasError && linksResult.Error is not BulkDeleteOperationFailedError)
        {
            return Result.FromError(new UnexpectedError());
        }

        var rels = links.Data.Select(r => r.ToCoreModel()).ToList();
        if (rels.Count == 0)
        {
            return Result.Ok();
        }

        var typeIds = rels.Select(r => r.TypeId).ToHashSet();
        var types = await relTypeRepo.GetManyByExpression(t => typeIds.Contains(t.Id), ct);
        if (types.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        // A link's type can't be deleted while the link exists, so every type is found here.
        var typeById = types.Data.ToDictionary(t => t.Id, t => t.ToCoreModel());

        var removalsByOtherItem = rels
            .Select(rel => new WorkItemLink(rel, typeById[rel.TypeId], rel.SourceId == id ? rel.TargetId : rel.SourceId))
            .GroupBy(otherSide => otherSide.ViewedFromId);

        foreach (var group in removalsByOtherItem)
        {
            var changes = group
                .Select(otherSide => new RevisionChange(
                    WorkItemRevisionProperty.Link,
                    id,
                    RevisionSnapshots.LinkValue(otherSide.Label, itemKey),
                    null,
                    null,
                    RelTypeId: otherSide.Rel.TypeId))
                .ToList();

            var recordResult = await historyWriter.Record(group.Key, actorId, WorkItemRevisionKind.Updated, changes, ct);
            if (recordResult.HasError)
            {
                return recordResult;
            }
        }

        return Result.Ok();
    }

    private async Task<Result<WorkItem>> ApplyParentUpdate(WorkItem existing, WorkItemEntity? newParent, Guid actorId, CancellationToken ct)
    {
        var parentId = newParent?.Id;

        // Setting the parent it already has still runs the update, but records nothing.
        var changes = new List<RevisionChange>();
        if (existing.ParentId != parentId)
        {
            var change = await BuildParentChange(existing.ParentId, newParent, ct);
            if (change.HasError)
            {
                return Result.FromError<WorkItem>(change.Error);
            }

            changes.Add(change.Data);
        }

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var updateResult = await workItemRepo.Update(existing.Id, updates => updates.AddUpdate(w => w.ParentId, _ => parentId), ct);
            if (updateResult.HasError)
            {
                return MapItemUpdateError(updateResult.Error);
            }

            return await historyWriter.Record(existing.Id, actorId, WorkItemRevisionKind.Updated, changes, ct);
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItem>(transactionResult.Error)
            : Result.Ok(existing with { ParentId = parentId, UpdatedAt = DateTime.UtcNow });
    }

    private async Task<Result<RevisionChange>> BuildParentChange(Guid? oldParentId, WorkItemEntity? newParent, CancellationToken ct)
    {
        var parents = new List<WorkItemEntity>();
        if (newParent is not null)
        {
            parents.Add(newParent);
        }

        if (oldParentId is not null)
        {
            var oldParent = await workItemRepo.GetById(oldParentId.Value, ct);
            if (!oldParent.HasError)
            {
                parents.Add(oldParent.Data);
            }
            else if (oldParent.Error is not EntityNotFoundError<WorkItemEntity>)
            {
                return Result.FromError<RevisionChange>(new UnexpectedError());
            }
        }

        var keys = await RevisionSnapshots.LoadItemKeys(parents, projectRepo, ct);
        if (keys.HasError)
        {
            return Result.FromError<RevisionChange>(keys.Error);
        }

        return Result.Ok(new RevisionChange(
            WorkItemRevisionProperty.Parent,
            oldParentId,
            RevisionSnapshots.Lookup(keys.Data, oldParentId),
            newParent?.Id,
            RevisionSnapshots.Lookup(keys.Data, newParent?.Id)));
    }

    private async Task<Result<IReadOnlyList<RevisionChange>>> BuildCreatedChanges(
        WorkItem item,
        string projectKey,
        WorkItemEntity? parent,
        Guid statusId,
        List<WorkItemField> values,
        CancellationToken ct)
    {
        var statusNames = await LoadStatusNames([statusId], ct);
        if (statusNames.HasError)
        {
            return Result.FromError<IReadOnlyList<RevisionChange>>(statusNames.Error);
        }

        var assigneeNames = await RevisionSnapshots.LoadUserNames([item.AssignedToId], userRepo, ct);
        if (assigneeNames.HasError)
        {
            return Result.FromError<IReadOnlyList<RevisionChange>>(assigneeNames.Error);
        }

        var fieldLabels = await RevisionSnapshots.LoadFieldRefLabels(values, tplFieldOptionRepo, userRepo, ct);
        if (fieldLabels.HasError)
        {
            return Result.FromError<IReadOnlyList<RevisionChange>>(fieldLabels.Error);
        }

        var changes = new List<RevisionChange> { new(WorkItemRevisionProperty.Title, null, null, null, item.Title) };

        if (item.Description is not null)
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.Description, null, null, null, item.Description));
        }

        if (item.Points is not null)
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.Points, null, null, null, RevisionSnapshots.Points(item.Points)));
        }

        if (item.AssignedToId is not null)
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.AssignedTo, null, null, item.AssignedToId, RevisionSnapshots.Lookup(assigneeNames.Data, item.AssignedToId)));
        }

        changes.Add(new RevisionChange(WorkItemRevisionProperty.Status, null, null, statusId, RevisionSnapshots.Lookup(statusNames.Data, statusId)));

        if (parent is not null)
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.Parent, null, null, parent.Id, RevisionSnapshots.ItemKey(projectKey, parent.Number)));
        }

        changes.AddRange(values.Select(v => RevisionSnapshots.FieldChange(v.FieldId, null, v, fieldLabels.Data)));

        return Result.Ok<IReadOnlyList<RevisionChange>>(changes);
    }

    /// <summary>One change per property whose value differs from <paramref name="existing"/>'s.</summary>
    private async Task<Result<IReadOnlyList<RevisionChange>>> BuildUpdatedChanges(
        WorkItem existing,
        string title,
        string? description,
        decimal? points,
        Guid? assignedToId,
        CancellationToken ct)
    {
        var changes = new List<RevisionChange>();

        if (!string.Equals(existing.Title, title, StringComparison.Ordinal))
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.Title, null, existing.Title, null, title));
        }

        if (!string.Equals(existing.Description, description, StringComparison.Ordinal))
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.Description, null, existing.Description, null, description));
        }

        if (existing.Points != points)
        {
            changes.Add(new RevisionChange(WorkItemRevisionProperty.Points, null, RevisionSnapshots.Points(existing.Points), null, RevisionSnapshots.Points(points)));
        }

        if (existing.AssignedToId != assignedToId)
        {
            var names = await RevisionSnapshots.LoadUserNames([existing.AssignedToId, assignedToId], userRepo, ct);
            if (names.HasError)
            {
                return Result.FromError<IReadOnlyList<RevisionChange>>(names.Error);
            }

            changes.Add(new RevisionChange(
                WorkItemRevisionProperty.AssignedTo,
                existing.AssignedToId,
                RevisionSnapshots.Lookup(names.Data, existing.AssignedToId),
                assignedToId,
                RevisionSnapshots.Lookup(names.Data, assignedToId)));
        }

        return Result.Ok<IReadOnlyList<RevisionChange>>(changes);
    }

    private async Task<Result<IReadOnlyDictionary<Guid, string>>> LoadStatusNames(IEnumerable<Guid> statusIds, CancellationToken ct)
    {
        var ids = statusIds.ToHashSet();
        var statuses = await statusRepo.GetManyByExpression(s => ids.Contains(s.Id), ct);

        return statuses.HasError
            ? Result.FromError<IReadOnlyDictionary<Guid, string>>(new UnexpectedError())
            : Result.Ok<IReadOnlyDictionary<Guid, string>>(statuses.Data.ToDictionary(s => s.Id, s => s.Name));
    }

    private async Task<Result<IReadOnlyDictionary<Guid, string>>> LoadSprintNames(IEnumerable<Guid?> sprintIds, CancellationToken ct)
    {
        var ids = sprintIds.OfType<Guid>().ToHashSet();
        if (ids.Count == 0)
        {
            return Result.Ok<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        var sprints = await sprintRepo.GetManyByExpression(s => ids.Contains(s.Id), ct);

        return sprints.HasError
            ? Result.FromError<IReadOnlyDictionary<Guid, string>>(new UnexpectedError())
            : Result.Ok<IReadOnlyDictionary<Guid, string>>(sprints.Data.ToDictionary(s => s.Id, s => s.Name));
    }

    /// <summary>An item update that matched no row means the item vanished after its existence pre-check.</summary>
    private static Result MapItemUpdateError(Error error)
        => error switch
        {
            UpdateOperationFailedError => Result.FromError(new WorkItemNotFoundError()),
            _ => Result.FromError(new UnexpectedError()),
        };

    private async Task<Result<bool>> WouldCreateCycle(Guid itemId, Guid newParentId, CancellationToken ct)
    {
        var currentId = (Guid?)newParentId;

        while (currentId is not null)
        {
            if (currentId == itemId)
            {
                return Result.Ok(true);
            }

            var currentResult = await workItemRepo.GetById(currentId.Value, ct);
            if (currentResult.HasError)
            {
                return currentResult.Error switch
                {
                    EntityNotFoundError<WorkItemEntity> => Result.Ok(false),
                    _ => Result.FromError<bool>(new UnexpectedError()),
                };
            }

            currentId = currentResult.Data.ParentId;
        }

        return Result.Ok(false);
    }

    private async Task<Result> CheckUserExists(Guid userId, CancellationToken ct)
    {
        var result = await userRepo.GetById(userId, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<UserEntity> => Result.FromError(new UserNotFoundError()),
                _ => Result.FromError(new UnexpectedError()),
            };
        }

        return Result.Ok();
    }

    private async Task<Result> ValidateFieldValues(Guid typeId, List<WorkItemField> values, CancellationToken ct)
    {
        var typeFields = await tplFieldRepo.GetManyByExpression(f => f.TypeId == typeId, ct);
        if (typeFields.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        var fieldsById = typeFields.Data.ToDictionary(f => f.Id);

        var optionFieldIds = values
            .Where(v => fieldsById.TryGetValue(v.FieldId, out var field) && field.DataType is WorkItemFieldDataType.Option or WorkItemFieldDataType.MultiOption)
            .Select(v => v.FieldId)
            .ToHashSet();

        var validOptionPairs = new HashSet<(Guid FieldId, Guid OptionId)>();
        if (optionFieldIds.Count > 0)
        {
            var options = await tplFieldOptionRepo.GetManyByExpression(o => optionFieldIds.Contains(o.FieldId), ct);
            if (options.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            foreach (var option in options.Data)
            {
                validOptionPairs.Add((option.FieldId, option.Id));
            }
        }

        foreach (var value in values)
        {
            if (!fieldsById.TryGetValue(value.FieldId, out var field))
            {
                return Result.FromError(new FieldNotInWorkItemTypeError(value.FieldId));
            }

            if (!WorkItemFieldValueValidator.MatchesDataType(field.DataType, value))
            {
                return Result.FromError(new FieldValueTypeMismatchError(value.FieldId));
            }

            if (field.DataType is WorkItemFieldDataType.Option or WorkItemFieldDataType.MultiOption
                && !validOptionPairs.Contains((value.FieldId, value.ValueOptionId!.Value)))
            {
                return Result.FromError(new OptionNotValidForFieldError(value.FieldId, value.ValueOptionId!.Value));
            }
        }

        var duplicate = values
            .GroupBy(v => fieldsById[v.FieldId].DataType == WorkItemFieldDataType.MultiOption
                ? (v.FieldId, v.ValueOptionId)
                : (v.FieldId, null))
            .FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            return Result.FromError(new DuplicateFieldValueError(duplicate.Key.FieldId));
        }

        return CheckRequiredFieldsSupplied(values, typeFields.Data);
    }

    private static Result CheckRequiredFieldsSupplied(List<WorkItemField> values, IEnumerable<TplWorkItemFieldEntity> typeFields)
    {
        var suppliedFieldIds = values.Select(v => v.FieldId).ToHashSet();
        var missing = typeFields.FirstOrDefault(f => f.Required && !suppliedFieldIds.Contains(f.Id));

        return missing is null ? Result.Ok() : Result.FromError(new RequiredFieldMissingValueError(missing.Id));
    }
}
