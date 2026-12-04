using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.DataAccess.Queries;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.DataAccess.Abstractions;

/// <summary>
/// Read-only work item search. Unlike the entity repos, it filters across several tables (field values,
/// statuses, sprints, options), sorts, counts and pages in the database. Only live (not soft-deleted)
/// rows of any table are considered.
/// </summary>
public interface IWorkItemQueryRepo
{
    /// <summary>
    /// Runs <paramref name="query"/>, returning the <paramref name="limit"/> items after the first
    /// <paramref name="offset"/>, in query order, plus how many items match in total.
    /// </summary>
    Task<Result<WorkItemQueryResult>> Query(ResolvedWorkItemQuery query, int offset, int limit, CancellationToken ct);
}

/// <summary>One page of matching work items, and how many match across all pages.</summary>
public sealed record WorkItemQueryResult(IReadOnlyList<WorkItemEntity> Items, int Total);
