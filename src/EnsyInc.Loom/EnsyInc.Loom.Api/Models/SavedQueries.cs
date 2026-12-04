using System.Text.Json.Serialization;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>Fields for creating or replacing a saved query.</summary>
/// <param name="Name">The query's name. Unique among your saved queries.</param>
/// <param name="ProjectId">The project to tie the query to, if any. When set, running it only matches that project's items.</param>
/// <param name="IsShared">Whether every signed-in user can see and run the query. Only you can change or delete it either way.</param>
/// <param name="Filter">The filter, as for <c>POST /work-items/query</c>. Null or left out matches every work item.</param>
/// <param name="Sort">The sort, as for <c>POST /work-items/query</c>. Left out, items are ordered by status category, then status name.</param>
[PublicAPI]
public sealed record SaveQueryRequest(
    string Name,
    Guid? ProjectId,
    [property: JsonRequired] bool IsShared,
    WorkItemFilterRequest? Filter,
    WorkItemSortRequest? Sort);

/// <summary>A single saved query.</summary>
/// <param name="Id">The saved query's unique identifier.</param>
/// <param name="OwnerId">The user who created it, and the only one who can change or delete it.</param>
/// <param name="Name">The query's name.</param>
/// <param name="ProjectId">The project the query is tied to, if any.</param>
/// <param name="IsShared">Whether every signed-in user can see and run the query.</param>
/// <param name="IsMine">Whether the signed-in user owns the query.</param>
/// <param name="Filter">The filter, as saved.</param>
/// <param name="Sort">The sort, as saved, if any.</param>
/// <param name="CreatedAt">When the query was created, in UTC.</param>
/// <param name="UpdatedAt">When the query was last updated, in UTC. Populated when the query is created.</param>
[PublicAPI]
public sealed record GetSavedQueryResponse(
    Guid Id,
    Guid OwnerId,
    string Name,
    Guid? ProjectId,
    bool IsShared,
    bool IsMine,
    WorkItemFilterRequest Filter,
    WorkItemSortRequest? Sort,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>The saved queries the signed-in user can see.</summary>
/// <param name="SavedQueries">Their own and everyone's shared ones, ordered by name.</param>
[PublicAPI]
public sealed record GetSavedQueriesResponse(IEnumerable<GetSavedQueryResponse> SavedQueries);
