using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// The pure "which item goes where" decisions made when a sprint closes, kept free of repos so they
/// can be tested on their own.
/// </summary>
internal static class SprintCarryover
{
    /// <summary>
    /// The sprint unfinished items are carried over to: the earliest-starting <see cref="SprintState.Planned"/>
    /// sprint among <paramref name="projectSprints"/> (ties broken by earliest creation, then id), or
    /// null when there is none. Sprints in other states are ignored.
    /// </summary>
    public static Sprint? PickNextSprint(IEnumerable<Sprint> projectSprints)
        => projectSprints
            .Where(s => s.State == SprintState.Planned)
            .OrderBy(s => s.StartDate)
            .ThenBy(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .FirstOrDefault();

    /// <summary>
    /// Splits the closing sprint's items by their status category: done items are completed (they stay
    /// with the closed sprint); the rest are carried over when <paramref name="nextSprintId"/> is set,
    /// or returned to the backlog when it isn't. Each list keeps the input order.
    /// </summary>
    public static SprintCarryoverPlan Plan(IEnumerable<(Guid WorkItemId, StatusCategory Category)> items, Guid? nextSprintId)
    {
        var completed = new List<Guid>();
        var unfinished = new List<Guid>();

        foreach (var (workItemId, category) in items)
        {
            (category == StatusCategory.Done ? completed : unfinished).Add(workItemId);
        }

        return nextSprintId is null
            ? new SprintCarryoverPlan(completed, [], unfinished)
            : new SprintCarryoverPlan(completed, unfinished, []);
    }
}

/// <summary>Where each of a closing sprint's items goes. See <see cref="SprintCarryover.Plan"/>.</summary>
internal sealed record SprintCarryoverPlan(
    IReadOnlyList<Guid> Completed,
    IReadOnlyList<Guid> CarriedOver,
    IReadOnlyList<Guid> ReturnedToBacklog);
