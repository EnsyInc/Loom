namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A sprint's burndown: its scope and progress at the end of each UTC day it has run so far.
/// </summary>
/// <param name="SprintId">The sprint.</param>
/// <param name="Capacity">The sprint's planned capacity in points, if set.</param>
/// <param name="Days">One entry per day, oldest first. Empty for a sprint that hasn't started.</param>
public sealed record SprintBurndown(Guid SprintId, decimal? Capacity, IReadOnlyList<SprintBurndownDay> Days);

/// <summary>
/// The sprint's scope and progress at the end of one UTC day (or at its close, on the day it closed).
/// </summary>
/// <param name="Date">The UTC day.</param>
/// <param name="ScopePoints">Points of the items in the sprint. Items without points count as 0.</param>
/// <param name="CompletedPoints">Points of the in-scope items whose status was in the Done category.</param>
/// <param name="RemainingPoints"><paramref name="ScopePoints"/> minus <paramref name="CompletedPoints"/>.</param>
/// <param name="ScopeItems">How many items were in the sprint.</param>
/// <param name="CompletedItems">How many of them were done.</param>
public sealed record SprintBurndownDay(
    DateOnly Date,
    decimal ScopePoints,
    decimal CompletedPoints,
    decimal RemainingPoints,
    int ScopeItems,
    int CompletedItems);
