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
    WorkItemHistoryWriter historyWriter) : IWorkItemLinksService
{
    public async Task<Result<IEnumerable<WorkItemLink>>> ListLinks(Guid workItemId, CancellationToken ct)
    {
        var itemCheck = await GetWorkItem(workItemId, new WorkItemNotFoundError(), ct);
        if (itemCheck.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(itemCheck.Error);
        }

        var rels = await relRepo.GetManyByExpression(r => r.SourceId == workItemId || r.TargetId == workItemId, ct);
        if (rels.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemLink>>(new UnexpectedError());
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

    public async Task<Result<WorkItemLink>> CreateLink(Guid sourceId, Guid typeId, Guid targetId, Guid actorId, CancellationToken ct)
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

        var target = await GetWorkItem(targetId, new LinkTargetNotFoundError(), ct);
        if (target.HasError)
        {
            return Result.FromError<WorkItemLink>(target.Error);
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

            return await RecordOnBothItems(changes.Data, actorId, ct);
        }, ct);

        return transactionResult.HasError
            ? Result.FromError<WorkItemLink>(transactionResult.Error)
            : Result.Ok(new WorkItemLink(inserted!.ToCoreModel(), type, sourceId));
    }

    public async Task<Result> SoftDeleteLink(Guid workItemId, Guid linkId, Guid actorId, CancellationToken ct)
    {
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

            return await RecordOnBothItems(changes.Data, actorId, ct);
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
