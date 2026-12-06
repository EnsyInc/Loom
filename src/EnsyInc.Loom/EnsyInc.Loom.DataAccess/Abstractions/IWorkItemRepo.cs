using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Interfaces;

namespace EnsyInc.Loom.DataAccess.Abstractions;

public interface IWorkItemRepo : IRepository<WorkItemEntity>
{
    /// <summary>
    /// Gets the id of the project the item is (or, if soft-deleted, was) in, or null when no item with
    /// <paramref name="id"/> was ever created. Unlike the other reads, it also sees soft-deleted items, so access
    /// to a deleted item's history can still be checked.
    /// </summary>
    Task<Result<Guid?>> GetProjectIdIncludingDeleted(Guid id, CancellationToken ct);

    /// <summary>
    /// Like <see cref="GetProjectIdIncludingDeleted"/> for many items at once: maps each id that was ever created
    /// (soft-deleted ones included) to its project's id. Ids that never existed are left out.
    /// </summary>
    Task<Result<IReadOnlyDictionary<Guid, Guid>>> GetProjectIdsIncludingDeleted(IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
