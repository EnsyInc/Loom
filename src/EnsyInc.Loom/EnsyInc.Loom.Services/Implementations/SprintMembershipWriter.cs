using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// Opens and closes a work item's stints in sprints (<see cref="SprintWorkItem"/> rows). Shared by
/// every service that moves items between sprints; meant to be called inside the caller's
/// <see cref="IUnitOfWork.RunInTransaction"/> together with the <c>WorkItem.SprintId</c> update, so
/// the membership rows and the item's current sprint never disagree.
/// </summary>
internal sealed class SprintMembershipWriter(ISprintWorkItemRepo sprintWorkItemRepo)
{
    /// <summary>
    /// Ends the item's open stint, if it has one, at <paramref name="now"/> for <paramref name="reason"/>.
    /// An item with no open stint is left alone. Any repo failure returns <see cref="UnexpectedError"/>.
    /// </summary>
    public async Task<Result> CloseOpenStint(Guid workItemId, DateTime now, SprintExitReason reason, CancellationToken ct)
    {
        var open = await sprintWorkItemRepo.GetManyByExpression(m => m.WorkItemId == workItemId && m.LeftAt == null, ct);
        if (open.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        foreach (var stint in open.Data)
        {
            var updateResult = await sprintWorkItemRepo.Update(stint.Id, updates =>
            {
                updates.AddUpdate(m => m.LeftAt, _ => now);
                updates.AddUpdate(m => m.ExitReason, _ => (SprintExitReason?)reason);
            }, ct);

            if (updateResult.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }
        }

        return Result.Ok();
    }

    /// <summary>
    /// Opens a new stint of the item in <paramref name="sprintId"/>, joined at <paramref name="now"/>.
    /// <paramref name="carriedOverFromSprintId"/> is set when a sprint close carried the item over.
    /// Any insert failure (including the item already having an open stint) returns <see cref="UnexpectedError"/>.
    /// </summary>
    public async Task<Result> OpenStint(Guid sprintId, Guid workItemId, DateTime now, Guid? carriedOverFromSprintId, CancellationToken ct)
    {
        // Insert, not InsertAtomic: the latter opens its own transaction, which can't nest inside
        // the one the caller's RunInTransaction already has open on this connection.
        var stint = new SprintWorkItem
        {
            SprintId = sprintId,
            WorkItemId = workItemId,
            JoinedAt = now,
            CarriedOverFromSprintId = carriedOverFromSprintId,
        };

        var insertResult = await sprintWorkItemRepo.Insert(stint.ToEntityModel(), ct);

        return insertResult.HasError
            ? Result.FromError(new UnexpectedError())
            : Result.Ok();
    }
}
