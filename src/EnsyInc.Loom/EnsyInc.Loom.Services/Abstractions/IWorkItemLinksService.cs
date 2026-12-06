using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <remarks>
/// Every method takes the <see cref="Caller"/>. Listing an item's links needs any role in its project, and adding
/// or removing one needs Contributor there (adding also needs the target to be visible); an item in a project the
/// caller can't see fails with its NotFound error, a role too low with <see cref="Core.Errors.ForbiddenError"/>.
/// Every mutating method records the change in the history of both linked items, as made by the caller, in the
/// same transaction as the mutation itself.
/// </remarks>
public interface IWorkItemLinksService
{
    /// <summary>
    /// Lists every link the item is on either end of, each seen from the item's side, leaving out links whose
    /// other item is in a project the caller can't see.
    /// </summary>
    public Task<Result<IEnumerable<WorkItemLink>>> ListLinks(Caller caller, Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Links <paramref name="sourceId"/> to <paramref name="targetId"/> with the given relationship
    /// type. A symmetric type's link is stored with the lower id as source; the returned link is
    /// still seen from <paramref name="sourceId"/>'s side.
    /// </summary>
    public Task<Result<WorkItemLink>> CreateLink(Caller caller, Guid sourceId, Guid typeId, Guid targetId, CancellationToken ct);

    /// <summary>Removes a link the item is on either end of. Idempotent.</summary>
    public Task<Result> SoftDeleteLink(Caller caller, Guid workItemId, Guid linkId, CancellationToken ct);
}
