namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// The outcome of closing a sprint: the closed sprint, and where each of its work items went.
/// </summary>
/// <param name="Sprint">The sprint, now closed.</param>
/// <param name="CarriedOverToSprintId">The planned sprint unfinished items were carried over to, or null when there was none (they went back to the backlog).</param>
/// <param name="CompletedItemIds">Items that were done. They stay attached to the closed sprint.</param>
/// <param name="CarriedOverItemIds">Unfinished items moved to <paramref name="CarriedOverToSprintId"/>.</param>
/// <param name="ReturnedToBacklogItemIds">Unfinished items moved back to the backlog.</param>
public sealed record SprintCloseResult(
    Sprint Sprint,
    Guid? CarriedOverToSprintId,
    IReadOnlyList<Guid> CompletedItemIds,
    IReadOnlyList<Guid> CarriedOverItemIds,
    IReadOnlyList<Guid> ReturnedToBacklogItemIds);
