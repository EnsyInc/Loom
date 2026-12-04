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
}
