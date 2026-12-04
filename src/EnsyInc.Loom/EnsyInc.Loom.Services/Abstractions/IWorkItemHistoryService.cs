using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IWorkItemHistoryService
{
    /// <summary>
    /// Gets the item's revisions with their changes, oldest first. Succeeds for a live item (with
    /// an empty list if nothing was recorded yet) and for a deleted item that has history; fails
    /// with <see cref="Core.Errors.WorkItemNotFoundError"/> otherwise, or when the item is (or was) in a
    /// project <paramref name="caller"/> can't see.
    /// </summary>
    public Task<Result<IEnumerable<WorkItemRevisionWithChanges>>> GetHistory(Caller caller, Guid workItemId, CancellationToken ct);
}
