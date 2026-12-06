using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <summary>
/// Manages saved work item queries. A saved query is visible to its owner and, when shared, to every
/// signed-in user who can see its project (if it is tied to one); only its owner can change or delete it. Another
/// user's query the caller can't see is reported as not found, so its existence isn't leaked.
/// </summary>
public interface ISavedQueriesService
{
    /// <summary>
    /// The caller's own saved queries plus everyone's shared ones (except those tied to a project the caller can't
    /// see), ordered by name. With <paramref name="projectId"/>, only those tied to that project.
    /// </summary>
    public Task<Result<IEnumerable<SavedQuery>>> ListSavedQueries(Caller caller, Guid? projectId, CancellationToken ct);

    /// <summary>Gets a saved query the caller can see.</summary>
    public Task<Result<SavedQuery>> GetSavedQuery(Guid id, Caller caller, CancellationToken ct);

    /// <summary>
    /// Saves a new query owned by <see cref="SavedQuery.OwnerId"/> (the caller), after validating its project, filter
    /// and sort. A project the caller can't see is reported as not found.
    /// </summary>
    public Task<Result<SavedQuery>> CreateSavedQuery(Caller caller, SavedQuery query, CancellationToken ct);

    /// <summary>
    /// Replaces a saved query's name, project, sharing, filter and sort. Only its owner can do this. A project the
    /// caller can't see is reported as not found.
    /// </summary>
    public Task<Result<SavedQuery>> UpdateSavedQuery(
        Guid id,
        Caller caller,
        string name,
        Guid? projectId,
        bool isShared,
        WorkItemFilter filter,
        WorkItemSort? sort,
        CancellationToken ct);

    /// <summary>
    /// Deletes a saved query. Only its owner can do this. Idempotent: a query that doesn't exist (or that the
    /// caller can't see) counts as already deleted.
    /// </summary>
    public Task<Result> SoftDeleteSavedQuery(Guid id, Caller caller, CancellationToken ct);

    /// <summary>
    /// Runs a saved query the caller can see, as the caller (whom <c>me</c> stands for, and whose project visibility
    /// applies, whoever owns the query), restricted to its project when it is tied to one. Conditions that no longer
    /// validate (e.g. a field or option deleted since it was saved) match nothing and add a warning.
    /// </summary>
    public Task<Result<WorkItemQueryPage>> RunSavedQuery(Guid id, Caller caller, QueryPaging paging, CancellationToken ct);
}
