using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <summary>Runs structured work item queries: a <see cref="WorkItemFilter"/> plus an optional sort, paged.</summary>
public interface IWorkItemQueriesService
{
    /// <summary>
    /// Checks the filter's field conditions and the sort against the current field definitions,
    /// without running the query. Fails with <see cref="Core.Errors.WorkItemQueryInvalidError"/>.
    /// </summary>
    public Task<Result> ValidateQuery(WorkItemFilter filter, WorkItemSort? sort, CancellationToken ct);

    /// <summary>
    /// Runs the query as <paramref name="caller"/> (whom <c>me</c> stands for), returning one page of
    /// matching live work items and the total count. Only items of projects the caller can see match (every
    /// project for a site admin); the count and paging only take those into account. <paramref name="scopeProjectId"/>,
    /// when set, is ANDed in as a further project restriction. A field condition or sort that doesn't validate either
    /// fails the call with <see cref="Core.Errors.WorkItemQueryInvalidError"/>
    /// (<see cref="InvalidConditionHandling.Reject"/>) or matches nothing / falls back to the default order
    /// and adds a warning (<see cref="InvalidConditionHandling.MatchNothing"/>).
    /// </summary>
    public Task<Result<WorkItemQueryPage>> RunQuery(
        WorkItemFilter filter,
        WorkItemSort? sort,
        Guid? scopeProjectId,
        Caller caller,
        QueryPaging paging,
        InvalidConditionHandling handling,
        CancellationToken ct);
}
