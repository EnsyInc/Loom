using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// Appends a <see cref="WorkItemRevision"/> and its changes to a work item's history. Shared by
/// every service that mutates work items; meant to be called inside the caller's
/// <see cref="IUnitOfWork.RunInTransaction"/> so a failed history write rolls back the mutation.
/// </summary>
internal sealed class WorkItemHistoryWriter(
    IWorkItemRevisionRepo revisionRepo,
    IWorkItemRevisionChangeRepo changeRepo)
{
    /// <summary>
    /// Records one revision on <paramref name="workItemId"/> made by <paramref name="actorId"/>.
    /// An <see cref="WorkItemRevisionKind.Updated"/> revision with no changes writes nothing;
    /// <see cref="WorkItemRevisionKind.Created"/> and <see cref="WorkItemRevisionKind.Deleted"/>
    /// always write the revision. Any insert failure returns <see cref="UnexpectedError"/>.
    /// </summary>
    public async Task<Result> Record(
        Guid workItemId,
        Guid actorId,
        WorkItemRevisionKind kind,
        IReadOnlyList<RevisionChange> changes,
        CancellationToken ct)
    {
        if (kind == WorkItemRevisionKind.Updated && changes.Count == 0)
        {
            return Result.Ok();
        }

        // Insert, not InsertAtomic: the latter opens its own transaction, which can't nest inside
        // the one the caller's RunInTransaction already has open on this connection.
        var revision = new WorkItemRevision { WorkItemId = workItemId, ChangedById = actorId, Kind = kind };
        var revisionResult = await revisionRepo.Insert(revision.ToEntityModel(), ct);
        if (revisionResult.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        if (changes.Count == 0)
        {
            return Result.Ok();
        }

        var revisionId = revisionResult.Data.Id;
        var changeEntities = changes.Select(c => new WorkItemRevisionChange
        {
            RevisionId = revisionId,
            Property = c.Property,
            FieldId = c.FieldId,
            RelTypeId = c.RelTypeId,
            OldRefId = c.OldRefId,
            NewRefId = c.NewRefId,
            OldValue = c.OldValue,
            NewValue = c.NewValue,
        }.ToEntityModel());

        var changesResult = await changeRepo.Insert(changeEntities, ct);

        return changesResult.HasError
            ? Result.FromError(new UnexpectedError())
            : Result.Ok();
    }
}
