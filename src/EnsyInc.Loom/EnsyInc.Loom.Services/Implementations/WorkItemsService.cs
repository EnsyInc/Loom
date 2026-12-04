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
    IUnitOfWork unitOfWork) : IWorkItemsService
{
    public async Task<Result<IEnumerable<WorkItem>>> ListWorkItems(Guid? projectId, Guid? statusId, Guid? assignedToId, Guid? typeId, CancellationToken ct)
    {
        var items = await workItemRepo.GetManyByExpression(w =>
            (projectId == null || w.ProjectId == projectId) &&
            (statusId == null || w.StatusId == statusId) &&
            (assignedToId == null || w.AssignedToId == assignedToId) &&
            (typeId == null || w.TypeId == typeId), ct);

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

    public async Task<Result<WorkItem>> GetWorkItem(Guid id, CancellationToken ct)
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

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<WorkItem>> CreateWorkItem(WorkItem item, IEnumerable<WorkItemField> fieldValues, CancellationToken ct)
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

        if (item.ParentId is not null)
        {
            var parentResult = await workItemRepo.GetById(item.ParentId.Value, ct);
            if (parentResult.HasError)
            {
                return parentResult.Error switch
                {
                    EntityNotFoundError<WorkItemEntity> => Result.FromError<WorkItem>(new WorkItemNotFoundError()),
                    _ => Result.FromError<WorkItem>(new UnexpectedError()),
                };
            }

            if (parentResult.Data.ProjectId != item.ProjectId)
            {
                return Result.FromError<WorkItem>(new ParentMustBeInSameProjectError());
            }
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

            if (values.Count == 0)
            {
                return Result.Ok();
            }

            // Insert, not InsertAtomic: the latter opens its own transaction, which can't nest
            // inside the one RunInTransaction already has open on this connection. Atomicity here
            // instead comes from the outer transaction rolling back the whole operation on error.
            var fieldEntities = values.Select(v => (v with { WorkItemId = insertedEntity.Id }).ToEntityModel());
            var fieldsInsertResult = await fieldValueRepo.Insert(fieldEntities, ct);

            return fieldsInsertResult.HasError
                ? Result.FromError(new UnexpectedError())
                : Result.Ok();
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItem>(transactionResult.Error)
            : Result.Ok(insertedEntity!.ToCoreModel());
    }

    public async Task<Result<WorkItem>> UpdateWorkItem(Guid id, string title, string? description, decimal? points, Guid? assignedToId, CancellationToken ct)
    {
        var existing = await GetWorkItem(id, ct);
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

        var updateResult = await workItemRepo.Update(id, updates =>
        {
            updates.AddUpdate(w => w.Title, _ => title);
            updates.AddUpdate(w => w.Description, _ => description);
            updates.AddUpdate(w => w.Points, _ => points);
            updates.AddUpdate(w => w.AssignedToId, _ => assignedToId);
        }, ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<WorkItem>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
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

    public async Task<Result<WorkItem>> TransitionStatus(Guid id, Guid newStatusId, CancellationToken ct)
    {
        var existing = await GetWorkItem(id, ct);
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

        var updateResult = await workItemRepo.Update(id, updates => updates.AddUpdate(w => w.StatusId, _ => newStatusId), ct);
        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<WorkItem>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing.Data with { StatusId = newStatusId, UpdatedAt = DateTime.UtcNow });
    }

    public async Task<Result<WorkItem>> SetParent(Guid id, Guid? parentId, CancellationToken ct)
    {
        var existing = await GetWorkItem(id, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItem>(existing.Error);
        }

        if (parentId is null)
        {
            return await ApplyParentUpdate(existing.Data, null, ct);
        }

        if (parentId == id)
        {
            return Result.FromError<WorkItem>(new WorkItemCannotBeItsOwnParentError());
        }

        var parentResult = await workItemRepo.GetById(parentId.Value, ct);
        if (parentResult.HasError)
        {
            return parentResult.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError<WorkItem>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
        }

        if (parentResult.Data.ProjectId != existing.Data.ProjectId)
        {
            return Result.FromError<WorkItem>(new ParentMustBeInSameProjectError());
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

        return await ApplyParentUpdate(existing.Data, parentId, ct);
    }

    public Task<Result> SoftDeleteWorkItem(Guid id, CancellationToken ct)
        => unitOfWork.RunInTransaction(async () =>
        {
            var result = await workItemRepo.SoftDelete(id, ct);

            if (result.HasError)
            {
                return result.Error switch
                {
                    DeleteOperationFailedError => Result.Ok(),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            // Direct children are orphaned (parentId cleared) rather than blocked or cascade-deleted.
            var children = await workItemRepo.GetManyByExpression(w => w.ParentId == id, ct);
            if (children.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            foreach (var child in children.Data)
            {
                var orphanResult = await workItemRepo.Update(child.Id, updates => updates.AddUpdate(w => w.ParentId, _ => null), ct);
                if (orphanResult.HasError)
                {
                    return Result.FromError(new UnexpectedError());
                }
            }

            // Also removes the item's field values, which are meaningless without it.
            var fieldValuesResult = await fieldValueRepo.SoftDelete(f => f.WorkItemId == id, ct);
            if (fieldValuesResult.HasError && fieldValuesResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            // And its links on either end, so a dangling link can't keep its relationship type
            // permanently blocked from deletion.
            var linksResult = await relRepo.SoftDelete(r => r.SourceId == id || r.TargetId == id, ct);
            if (linksResult.HasError && linksResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            return Result.Ok();
        }, ct);

    private async Task<Result<WorkItem>> ApplyParentUpdate(WorkItem existing, Guid? parentId, CancellationToken ct)
    {
        var updateResult = await workItemRepo.Update(existing.Id, updates => updates.AddUpdate(w => w.ParentId, _ => parentId), ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<WorkItem>(new WorkItemNotFoundError()),
                _ => Result.FromError<WorkItem>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing with { ParentId = parentId, UpdatedAt = DateTime.UtcNow });
    }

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
