using System.Text.Json.Serialization;

using EnsyInc.Loom.Core.Models;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>Fields for creating a new sprint. It starts out planned.</summary>
/// <param name="Name">The sprint's name. Unique within the project.</param>
/// <param name="StartDate">The sprint's first day.</param>
/// <param name="EndDate">The sprint's last day. Must not be before <paramref name="StartDate"/>.</param>
/// <param name="Capacity">How many points the team plans to complete in the sprint, if set.</param>
[PublicAPI]
public sealed record CreateSprintRequest(
    string Name,
    [property: JsonRequired] DateOnly StartDate,
    [property: JsonRequired] DateOnly EndDate,
    decimal? Capacity);

/// <summary>Fields for updating a planned or active sprint. Its state changes only by starting or closing it.</summary>
/// <param name="Name">The sprint's name. Unique within the project.</param>
/// <param name="StartDate">The sprint's first day.</param>
/// <param name="EndDate">The sprint's last day. Must not be before <paramref name="StartDate"/>.</param>
/// <param name="Capacity">How many points the team plans to complete in the sprint, if set.</param>
[PublicAPI]
public sealed record UpdateSprintRequest(
    string Name,
    [property: JsonRequired] DateOnly StartDate,
    [property: JsonRequired] DateOnly EndDate,
    decimal? Capacity);

/// <summary>A single sprint.</summary>
/// <param name="Id">The sprint's unique identifier.</param>
/// <param name="ProjectId">The project the sprint belongs to.</param>
/// <param name="Name">The sprint's name.</param>
/// <param name="StartDate">The sprint's first day.</param>
/// <param name="EndDate">The sprint's last day.</param>
/// <param name="Capacity">How many points the team plans to complete in the sprint, if set.</param>
/// <param name="State">Whether the sprint is planned, active or closed.</param>
/// <param name="StartedAt">When the sprint was started, in UTC, if it has been.</param>
/// <param name="ClosedAt">When the sprint was closed, in UTC, if it has been.</param>
/// <param name="CreatedAt">When the sprint was created, in UTC.</param>
/// <param name="UpdatedAt">When the sprint was last updated, in UTC. Populated when the sprint is created.</param>
[PublicAPI]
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

/// <summary>The outcome of closing a sprint: the closed sprint, and where each of its work items went.</summary>
/// <param name="Sprint">The sprint, now closed.</param>
/// <param name="CarriedOverToSprintId">The planned sprint unfinished items were carried over to (the project's planned sprint with the earliest start date), or null when there was none and they went back to the backlog.</param>
/// <param name="CompletedItemIds">Items that were done. They stay attached to the closed sprint.</param>
/// <param name="CarriedOverItemIds">Unfinished items moved to the sprint <paramref name="CarriedOverToSprintId"/> names.</param>
/// <param name="ReturnedToBacklogItemIds">Unfinished items moved back to the backlog.</param>
[PublicAPI]
public sealed record CloseSprintResponse(
    GetSprintResponse Sprint,
    Guid? CarriedOverToSprintId,
    IEnumerable<Guid> CompletedItemIds,
    IEnumerable<Guid> CarriedOverItemIds,
    IEnumerable<Guid> ReturnedToBacklogItemIds);

/// <summary>A project's sprints.</summary>
/// <param name="Sprints">The sprints, ordered by start date, then name.</param>
[PublicAPI]
public sealed record GetSprintsResponse(IEnumerable<GetSprintResponse> Sprints);

/// <summary>One stint of a work item in a sprint: the item, and when (and why) it joined and left.</summary>
/// <param name="WorkItemId">The work item's id.</param>
/// <param name="Key">The item's readable key, e.g. <c>PROJ-12</c>.</param>
/// <param name="Title">The item's current title.</param>
/// <param name="StatusId">The item's current status.</param>
/// <param name="Points">The item's current story points, if set.</param>
/// <param name="JoinedAt">When the item joined the sprint, in UTC.</param>
/// <param name="LeftAt">When the item left the sprint, in UTC, or null while it is still in it.</param>
/// <param name="ExitReason">Why the item left the sprint, or null while it is still in it.</param>
/// <param name="CarriedOverFromSprintId">The sprint the item was carried over from when that sprint closed, if this stint started that way.</param>
/// <param name="IsCurrent">Whether the item is still in the sprint (<paramref name="LeftAt"/> is null).</param>
[PublicAPI]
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

/// <summary>Every stint of a work item in a sprint, current and past.</summary>
/// <param name="Items">The stints, ordered by when the item joined. An item that was in the sprint several times appears once per stint; deleted items are left out.</param>
[PublicAPI]
public sealed record GetSprintItemsResponse(IEnumerable<GetSprintItemResponse> Items);

/// <summary>One stint of a work item in a sprint, as seen from the item.</summary>
/// <param name="SprintId">The sprint's id.</param>
/// <param name="SprintName">The sprint's current name.</param>
/// <param name="JoinedAt">When the item joined the sprint, in UTC.</param>
/// <param name="LeftAt">When the item left the sprint, in UTC, or null while it is still in it.</param>
/// <param name="ExitReason">Why the item left the sprint, or null while it is still in it.</param>
/// <param name="CarriedOverFromSprintId">The sprint the item was carried over from when that sprint closed, if this stint started that way.</param>
[PublicAPI]
public sealed record GetWorkItemSprintResponse(
    Guid SprintId,
    string SprintName,
    DateTime JoinedAt,
    DateTime? LeftAt,
    SprintExitReason? ExitReason,
    Guid? CarriedOverFromSprintId);

/// <summary>A work item's stints in sprints.</summary>
/// <param name="Sprints">The stints, ordered by when the item joined. Stints in sprints that were since deleted are left out.</param>
[PublicAPI]
public sealed record GetWorkItemSprintsResponse(IEnumerable<GetWorkItemSprintResponse> Sprints);

/// <summary>A sprint's burndown: its scope and progress at the end of each UTC day it has run so far.</summary>
/// <param name="SprintId">The sprint's id.</param>
/// <param name="Capacity">How many points the team plans to complete in the sprint, if set.</param>
/// <param name="Days">One entry per UTC day from the sprint's start date to the day it closed (or, while it is active, the earlier of its end date and today), oldest first. Empty for a planned sprint.</param>
[PublicAPI]
public sealed record GetSprintBurndownResponse(Guid SprintId, decimal? Capacity, IEnumerable<GetSprintBurndownDayResponse> Days);

/// <summary>
/// The sprint's scope and progress at the end of one UTC day (or at the moment it closed, on the day it
/// closed), reconstructed from its items' history. Items without points count as 0 points.
/// </summary>
/// <param name="Date">The UTC day.</param>
/// <param name="ScopePoints">Points of the items in the sprint. Items done when the sprint closed stay in its scope.</param>
/// <param name="CompletedPoints">Points of the in-scope items whose status was in the Done category.</param>
/// <param name="RemainingPoints"><paramref name="ScopePoints"/> minus <paramref name="CompletedPoints"/>.</param>
/// <param name="ScopeItems">How many items were in the sprint. An item counts once however many times it joined.</param>
/// <param name="CompletedItems">How many of the in-scope items were done.</param>
[PublicAPI]
public sealed record GetSprintBurndownDayResponse(
    DateOnly Date,
    decimal ScopePoints,
    decimal CompletedPoints,
    decimal RemainingPoints,
    int ScopeItems,
    int CompletedItems);
