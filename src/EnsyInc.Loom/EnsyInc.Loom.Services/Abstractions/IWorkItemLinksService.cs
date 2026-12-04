using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IWorkItemLinksService
{
    /// <summary>Lists every link the item is on either end of, each seen from the item's side.</summary>
    public Task<Result<IEnumerable<WorkItemLink>>> ListLinks(Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Links <paramref name="sourceId"/> to <paramref name="targetId"/> with the given relationship
    /// type. A symmetric type's link is stored with the lower id as source; the returned link is
    /// still seen from <paramref name="sourceId"/>'s side.
    /// </summary>
    public Task<Result<WorkItemLink>> CreateLink(Guid sourceId, Guid typeId, Guid targetId, CancellationToken ct);

    /// <summary>Removes a link the item is on either end of. Idempotent.</summary>
    public Task<Result> SoftDeleteLink(Guid workItemId, Guid linkId, CancellationToken ct);
}
