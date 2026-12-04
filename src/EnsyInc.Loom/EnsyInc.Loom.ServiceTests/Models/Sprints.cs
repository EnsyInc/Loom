namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record CreateSprintRequest(string Name, DateOnly StartDate, DateOnly EndDate, decimal? Capacity);

public sealed record UpdateSprintRequest(string Name, DateOnly StartDate, DateOnly EndDate, decimal? Capacity);

public sealed record GetSprintResponse(
    Guid Id,
    Guid ProjectId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal? Capacity,
    SprintState State,
    DateTime? StartedAt,
    DateTime? ClosedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record GetSprintsResponse(IEnumerable<GetSprintResponse> Sprints);

public sealed record CloseSprintResponse(
    GetSprintResponse Sprint,
    Guid? CarriedOverToSprintId,
    IEnumerable<Guid> CompletedItemIds,
    IEnumerable<Guid> CarriedOverItemIds,
    IEnumerable<Guid> ReturnedToBacklogItemIds);

public sealed record GetSprintItemResponse(
    Guid WorkItemId,
    string Key,
    string Title,
    Guid StatusId,
    decimal? Points,
    DateTime JoinedAt,
    DateTime? LeftAt,
    SprintExitReason? ExitReason,
    Guid? CarriedOverFromSprintId,
    bool IsCurrent);

public sealed record GetSprintItemsResponse(IEnumerable<GetSprintItemResponse> Items);

public sealed record GetWorkItemSprintResponse(
    Guid SprintId,
    string SprintName,
    DateTime JoinedAt,
    DateTime? LeftAt,
    SprintExitReason? ExitReason,
    Guid? CarriedOverFromSprintId);

public sealed record GetWorkItemSprintsResponse(IEnumerable<GetWorkItemSprintResponse> Sprints);

public sealed record GetSprintBurndownResponse(Guid SprintId, decimal? Capacity, IEnumerable<GetSprintBurndownDayResponse> Days);

public sealed record GetSprintBurndownDayResponse(
    DateOnly Date,
    decimal ScopePoints,
    decimal CompletedPoints,
    decimal RemainingPoints,
    int ScopeItems,
    int CompletedItems);
