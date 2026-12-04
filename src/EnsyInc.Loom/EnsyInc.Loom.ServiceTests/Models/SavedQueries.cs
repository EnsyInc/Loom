namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record SaveQueryRequest(
    string Name,
    Guid? ProjectId,
    bool IsShared,
    WorkItemFilterRequest? Filter,
    WorkItemSortRequest? Sort = null);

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

public sealed record GetSavedQueriesResponse(IEnumerable<GetSavedQueryResponse> SavedQueries);
