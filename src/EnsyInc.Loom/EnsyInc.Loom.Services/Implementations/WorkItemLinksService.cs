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
    IWorkItemRepo workItemRepo) : IWorkItemLinksService
{
    public async Task<Result<IEnumerable<WorkItemLink>>> ListLinks(Guid workItemId, CancellationToken ct)
    {
        var itemCheck = await CheckWorkItemExists(workItemId, new WorkItemNotFoundError(), ct);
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

    public async Task<Result<WorkItemLink>> CreateLink(Guid sourceId, Guid typeId, Guid targetId, CancellationToken ct)
    {
        if (sourceId == targetId)
        {
            return Result.FromError<WorkItemLink>(new WorkItemCannotLinkToItselfError());
        }

        var sourceCheck = await CheckWorkItemExists(sourceId, new WorkItemNotFoundError(), ct);
        if (sourceCheck.HasError)
        {
            return Result.FromError<WorkItemLink>(sourceCheck.Error);
        }

        var targetCheck = await CheckWorkItemExists(targetId, new LinkTargetNotFoundError(), ct);
        if (targetCheck.HasError)
        {
            return Result.FromError<WorkItemLink>(targetCheck.Error);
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

        var insertResult = await relRepo.Insert(rel.ToEntityModel(), ct);
        if (insertResult.HasError)
        {
            return insertResult.Error switch
            {
                UniqueConstraintViolationError => await BuildAlreadyExistsError(rel, ct),
                _ => Result.FromError<WorkItemLink>(new UnexpectedError()),
            };
        }

        return Result.Ok(new WorkItemLink(insertResult.Data.ToCoreModel(), type, sourceId));
    }

    public async Task<Result> SoftDeleteLink(Guid workItemId, Guid linkId, CancellationToken ct)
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

        var deleteResult = await relRepo.SoftDelete(linkId, ct);

        return deleteResult.HasError
            ? deleteResult.Error switch
            {
                DeleteOperationFailedError => Result.Ok(),
                _ => Result.FromError(new UnexpectedError()),
            }
            : Result.Ok();
    }

    /// <summary>
    /// A symmetric type stores one row per pair, lower id as source, so "A relates to B" and
    /// "B relates to A" collide on the unique index instead of both being stored.
    /// </summary>
    private static WorkItemRel ToCanonical(WorkItemRel rel, WorkItemRelType type)
        => type.IsSymmetric && rel.SourceId.CompareTo(rel.TargetId) > 0
            ? rel with { SourceId = rel.TargetId, TargetId = rel.SourceId }
            : rel;

    private async Task<Result> CheckWorkItemExists(Guid id, Error notFoundError, CancellationToken ct)
    {
        var result = await workItemRepo.GetById(id, ct);
        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError(notFoundError),
                _ => Result.FromError(new UnexpectedError()),
            };
        }

        return Result.Ok();
    }

    private async Task<Result<WorkItemLink>> BuildAlreadyExistsError(WorkItemRel rel, CancellationToken ct)
    {
        var existing = await relRepo.GetByExpression(
            r => r.TypeId == rel.TypeId && r.SourceId == rel.SourceId && r.TargetId == rel.TargetId, ct);

        return existing.HasError
            ? Result.FromError<WorkItemLink>(new UnexpectedError())
            : Result.FromError<WorkItemLink>(new WorkItemLinkAlreadyExistsError(existing.Data.Id));
    }
}
