using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <remarks>
/// Every mutating method takes the acting user's id (<c>actorId</c>) and records the change in the
/// history of both linked items, in the same transaction as the mutation itself.
/// </remarks>
public interface IWorkItemLinksService
{
    /// <summary>Lists every link the item is on either end of, each seen from the item's side.</summary>
    public Task<Result<IEnumerable<WorkItemLink>>> ListLinks(Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Links <paramref name="sourceId"/> to <paramref name="targetId"/> with the given relationship
    /// type. A symmetric type's link is stored with the lower id as source; the returned link is
    /// still seen from <paramref name="sourceId"/>'s side.
    /// </summary>
    public Task<Result<WorkItemLink>> CreateLink(Guid sourceId, Guid typeId, Guid targetId, Guid actorId, CancellationToken ct);

    /// <summary>Removes a link the item is on either end of. Idempotent.</summary>
    public Task<Result> SoftDeleteLink(Guid workItemId, Guid linkId, Guid actorId, CancellationToken ct);
}
