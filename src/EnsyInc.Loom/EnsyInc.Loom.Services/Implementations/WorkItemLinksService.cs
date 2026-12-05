using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class WorkItemLinksService(
    IWorkItemRelRepo relRepo,
    IWorkItemRelTypeRepo relTypeRepo,
    IWorkItemRepo workItemRepo,
    IProjectRepo projectRepo,
    IUnitOfWork unitOfWork,
    WorkItemHistoryWriter historyWriter,
    ProjectAccess projectAccess) : IWorkItemLinksService
{
    public async Task<Result<IEnumerable<WorkItemLink>>> ListLinks(Caller caller, Guid workItemId, CancellationToken ct)
    {
        var itemCheck = await GetWorkItem(workItemId, new WorkItemNotFoundError(), ct);
        if (itemCheck.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(itemCheck.Error);
        }

        var access = await projectAccess.RequireView(caller, itemCheck.Data.ProjectId, ct, new WorkItemNotFoundError());
        if (access.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(access.Error);
        }

        var allRels = await relRepo.GetManyByExpression(r => r.SourceId == workItemId || r.TargetId == workItemId, ct);
        if (allRels.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(new UnexpectedError());
        }

        var rels = await OmitLinksToInvisibleItems(caller, workItemId, allRels.Data.ToList(), ct);
        if (rels.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(rels.Error);
        }

        var typeIds = rels.Data.Select(r => r.TypeId).ToHashSet();
        var types = await relTypeRepo.GetManyByExpression(t => typeIds.Contains(t.Id), ct);
        if (types.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(new UnexpectedError());
        }

        var typeById = types.Data.ToDictionary(t => t.Id, t => t.ToCoreModel());

        // A link's type can't be deleted while the link exists, so every type is found here.
        var links = rels.Data
            .OrderBy(r => r.CreatedAt)
            .Select(r => new WorkItemLink(r.ToCoreModel(), typeById[r.TypeId], workItemId));

        return Result.Ok(links);
    }

    public async Task<Result<WorkItemLink>> CreateLink(Caller caller, Guid sourceId, Guid typeId, Guid targetId, CancellationToken ct)
    {
        if (sourceId == targetId)
        {
            return Result.FromError<WorkItemLink>(new WorkItemCannotLinkToItselfError());
        }

        var source = await GetWorkItem(sourceId, new WorkItemNotFoundError(), ct);
        if (source.HasError)
        {
            return Result.FromError<WorkItemLink>(source.Error);
        }

        var sourceAccess = await projectAccess.RequireContribute(caller, source.Data.ProjectId, ct, new WorkItemNotFoundError());
        if (sourceAccess.HasError)
        {
            return Result.FromError<WorkItemLink>(sourceAccess.Error);
        }

        var target = await GetWorkItem(targetId, new LinkTargetNotFoundError(), ct);
        if (target.HasError)
        {
            return Result.FromError<WorkItemLink>(target.Error);
        }

        // Linking only needs to see the target; it is changed (its history records the link) all the same.
        var targetAccess = await projectAccess.RequireView(caller, target.Data.ProjectId, ct, new LinkTargetNotFoundError());
        if (targetAccess.HasError)
        {
            return Result.FromError<WorkItemLink>(targetAccess.Error);
        }

        var typeResult = await relTypeRepo.GetById(typeId, ct);
        if (typeResult.HasError)
        {
            return typeResult.Error switch
            {
                EntityNotFoundError<WorkItemRelTypeEntity> => Result.FromError<WorkItemLink>(new WorkItemRelTypeNotFoundError()),
                _ => Result.FromError<WorkItemLink>(new UnexpectedError()),
            };
        }

        var type = typeResult.Data.ToCoreModel();
        var rel = ToCanonical(new WorkItemRel { TypeId = typeId, SourceId = sourceId, TargetId = targetId }, type);

        var changes = await BuildLinkChanges(rel, type, source.Data, target.Data, added: true, ct);
        if (changes.HasError)
        {
            return Result.FromError<WorkItemLink>(changes.Error);
        }

        WorkItemRelEntity? inserted = null;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var insertResult = await relRepo.Insert(rel.ToEntityModel(), ct);
            if (insertResult.HasError)
            {
                return insertResult.Error switch
                {
                    UniqueConstraintViolationError => await BuildAlreadyExistsError(rel, ct),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            inserted = insertResult.Data;

            return await RecordOnBothItems(changes.Data, caller.UserId, ct);
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItemLink>(transactionResult.Error)
            : Result.Ok(new WorkItemLink(inserted!.ToCoreModel(), type, sourceId));
    }

    public async Task<Result> SoftDeleteLink(Caller caller, Guid workItemId, Guid linkId, CancellationToken ct)
    {
        // An item that doesn't exist has no links (deleting an item removes them), so there's nothing to remove.
        var item = await workItemRepo.GetById(workItemId, ct);
        if (item.HasError)
        {
            return item.Error is EntityNotFoundError<WorkItemEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        // Likewise an item in a project the caller can't see, which to them doesn't exist.
        var access = await projectAccess.RequireForDelete(caller, item.Data.ProjectId, ProjectRole.Contributor, ct);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        if (!access.Data)
        {
            return Result.Ok();
        }

        var existing = await relRepo.GetById(linkId, ct);
        if (existing.HasError)
        {
            return existing.Error is EntityNotFoundError<WorkItemRelEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        // A link the item isn't on either end of is, from this item's point of view, not there.
        if (existing.Data.SourceId != workItemId && existing.Data.TargetId != workItemId)
        {
            return Result.Ok();
        }

        // A link to an item the caller can't see is left out of their list, so to them it isn't there either.
        // (A site admin sees everything.)
        if (!caller.IsSiteAdmin)
        {
            var otherVisible = await IsOtherEndVisible(caller, workItemId, existing.Data, ct);
            if (otherVisible.HasError)
            {
                return Result.FromError(otherVisible.Error);
            }

            if (!otherVisible.Data)
            {
                return Result.Ok();
            }
        }

        var rel = existing.Data.ToCoreModel();

        // A link's type can't be deleted while the link exists.
        var typeResult = await relTypeRepo.GetById(rel.TypeId, ct);
        if (typeResult.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        var items = await workItemRepo.GetManyByExpression(w => w.Id == rel.SourceId || w.Id == rel.TargetId, ct);
        if (items.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        var itemById = items.Data.ToDictionary(w => w.Id);
        var changes = await BuildLinkChanges(
            rel,
            typeResult.Data.ToCoreModel(),
            itemById.GetValueOrDefault(rel.SourceId),
            itemById.GetValueOrDefault(rel.TargetId),
            added: false,
            ct);
        if (changes.HasError)
        {
            return Result.FromError(changes.Error);
        }

        return await unitOfWork.RunInTransaction(async () =>
        {
            var deleteResult = await relRepo.SoftDelete(linkId, ct);
            if (deleteResult.HasError)
            {
                // Lost a race with a concurrent delete: already gone, and that delete recorded it.
                return deleteResult.Error switch
                {
                    DeleteOperationFailedError => Result.Ok(),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            return await RecordOnBothItems(changes.Data, caller.UserId, ct);
        }, ct);
    }

    /// <summary>
    /// A symmetric type stores one row per pair, lower id as source, so "A relates to B" and
    /// "B relates to A" collide on the unique index instead of both being stored.
    /// </summary>
    private static WorkItemRel ToCanonical(WorkItemRel rel, WorkItemRelType type)
        => type.IsSymmetric && rel.SourceId.CompareTo(rel.TargetId) > 0
            ? rel with { SourceId = rel.TargetId, TargetId = rel.SourceId }
            : rel;

    /// <summary>
    /// The link's addition (or removal) as recorded on each of its two items: each refers to the
    /// item at the other end, labeled from its own side. Either item may be null if it couldn't be
    /// read, which only leaves its key out of the snapshot.
    /// </summary>
    private async Task<Result<IReadOnlyList<(Guid WorkItemId, RevisionChange Change)>>> BuildLinkChanges(
        WorkItemRel rel,
        WorkItemRelType type,
        WorkItemEntity? source,
        WorkItemEntity? target,
        bool added,
        CancellationToken ct)
    {
        var items = new[] { source, target }.Where(i => i is not null).Select(i => i!);
        var keys = await RevisionSnapshots.LoadItemKeys(items, projectRepo, ct);
        if (keys.HasError)
        {
            return Result.FromError<IReadOnlyList<(Guid, RevisionChange)>>(keys.Error);
        }

        (Guid, RevisionChange) ChangeOn(Guid itemId)
        {
            var side = new WorkItemLink(rel, type, itemId);
            var otherId = side.RelatedWorkItemId;
            var value = RevisionSnapshots.LinkValue(side.Label, RevisionSnapshots.Lookup(keys.Data, otherId));

            var change = added
                ? new RevisionChange(WorkItemRevisionProperty.Link, null, null, otherId, value, RelTypeId: rel.TypeId)
                : new RevisionChange(WorkItemRevisionProperty.Link, otherId, value, null, null, RelTypeId: rel.TypeId);

            return (itemId, change);
        }

        return Result.Ok<IReadOnlyList<(Guid, RevisionChange)>>([ChangeOn(rel.SourceId), ChangeOn(rel.TargetId)]);
    }

    /// <summary>
    /// Leaves out the links of <paramref name="workItemId"/> whose item at the other end is in a project the caller
    /// can't see, so a link doesn't reveal that item.
    /// </summary>
    private async Task<Result<IReadOnlyList<WorkItemRelEntity>>> OmitLinksToInvisibleItems(Caller caller, Guid workItemId, IReadOnlyList<WorkItemRelEntity> rels, CancellationToken ct)
    {
        var visibility = await projectAccess.GetVisibleProjects(caller, ct);
        if (visibility.HasError)
        {
            return Result.FromError<IReadOnlyList<WorkItemRelEntity>>(visibility.Error);
        }

        if (visibility.Data.IsUnrestricted || rels.Count == 0)
        {
            return Result.Ok(rels);
        }

        var otherIds = rels.Select(r => r.SourceId == workItemId ? r.TargetId : r.SourceId).ToHashSet();
        var others = await workItemRepo.GetManyByExpression(w => otherIds.Contains(w.Id), ct);
        if (others.HasError)
        {
            return Result.FromError<IReadOnlyList<WorkItemRelEntity>>(new UnexpectedError());
        }

        var visibleIds = others.Data.Where(w => visibility.Data.CanSee(w.ProjectId)).Select(w => w.Id).ToHashSet();

        return Result.Ok<IReadOnlyList<WorkItemRelEntity>>(
            [.. rels.Where(r => visibleIds.Contains(r.SourceId == workItemId ? r.TargetId : r.SourceId))]);
    }

    /// <summary>Whether the caller can see the project of the item at the other end of <paramref name="rel"/> from <paramref name="workItemId"/>.</summary>
    private async Task<Result<bool>> IsOtherEndVisible(Caller caller, Guid workItemId, WorkItemRelEntity rel, CancellationToken ct)
    {
        var otherId = rel.SourceId == workItemId ? rel.TargetId : rel.SourceId;
        var otherProjectId = await workItemRepo.GetProjectIdIncludingDeleted(otherId, ct);
        if (otherProjectId.HasError)
        {
            return Result.FromError<bool>(otherProjectId.Error);
        }

        if (otherProjectId.Data is not { } projectId)
        {
            // Can't happen (links only join items that existed); nothing to hide then.
            return Result.Ok(true);
        }

        var role = await projectAccess.GetEffectiveRole(caller, projectId, ct);

        return role.HasError
            ? Result.FromError<bool>(role.Error)
            : Result.Ok(role.Data is not null);
    }

    private async Task<Result> RecordOnBothItems(IReadOnlyList<(Guid WorkItemId, RevisionChange Change)> changes, Guid actorId, CancellationToken ct)
    {
        foreach (var (workItemId, change) in changes)
        {
            var recordResult = await historyWriter.Record(workItemId, actorId, WorkItemRevisionKind.Updated, [change], ct);
            if (recordResult.HasError)
            {
                return recordResult;
            }
        }

        return Result.Ok();
    }

    private async Task<Result<WorkItemEntity>> GetWorkItem(Guid id, Error notFoundError, CancellationToken ct)
    {
        var result = await workItemRepo.GetById(id, ct);
        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError<WorkItemEntity>(notFoundError),
                _ => Result.FromError<WorkItemEntity>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data);
    }

    private async Task<Result> BuildAlreadyExistsError(WorkItemRel rel, CancellationToken ct)
    {
        var existing = await relRepo.GetByExpression(
            r => r.TypeId == rel.TypeId && r.SourceId == rel.SourceId && r.TargetId == rel.TargetId, ct);

        return existing.HasError
            ? Result.FromError(new UnexpectedError())
            : Result.FromError(new WorkItemLinkAlreadyExistsError(existing.Data.Id));
    }
}
