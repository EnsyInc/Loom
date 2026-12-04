using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// Computes a sprint's burndown from its membership rows and its items' recorded history, kept free
/// of repos so it can be tested on its own.
/// </summary>
internal static class SprintBurndownCalculator
{
    /// <summary>
    /// One entry per UTC day from the sprint's start date to its last day: the day it closed when it is
    /// closed, otherwise the earlier of its end date and <paramref name="today"/>. A planned sprint, or
    /// one whose last day is before its start date, has no days.
    /// <para>
    /// Each day is measured at its cutoff: the next day's 00:00 UTC, or the close time if that is earlier.
    /// An item is in scope when one of its stints in the sprint had joined before the cutoff and hadn't
    /// left by it (a stint that ended as <see cref="SprintExitReason.Completed"/> never leaves); it counts
    /// once however many stints it had. Its status and points at the cutoff come from
    /// <see cref="BurndownItem"/>'s history (see <see cref="ValueAt{T}"/>); null points count as 0.
    /// </para>
    /// </summary>
    /// <param name="sprint">The sprint.</param>
    /// <param name="stints">The sprint's membership rows. Rows of other sprints are ignored.</param>
    /// <param name="items">The items that count, by id. A stint whose item is missing (e.g. deleted) is ignored.</param>
    /// <param name="categoryByStatusId">Status categories. A status that's missing counts as not done.</param>
    /// <param name="today">Today's UTC date.</param>
    public static IReadOnlyList<SprintBurndownDay> Calculate(
        Sprint sprint,
        IEnumerable<SprintWorkItem> stints,
        IReadOnlyDictionary<Guid, BurndownItem> items,
        IReadOnlyDictionary<Guid, StatusCategory> categoryByStatusId,
        DateOnly today)
    {
        if (sprint.State == SprintState.Planned)
        {
            return [];
        }

        var closedAt = sprint.State == SprintState.Closed ? sprint.ClosedAt : null;
        var lastDay = closedAt is { } closed
            ? DateOnly.FromDateTime(closed)
            : (sprint.EndDate < today ? sprint.EndDate : today);

        var countedStints = stints
            .Where(s => s.SprintId == sprint.Id && items.ContainsKey(s.WorkItemId))
            .ToList();

        var days = new List<SprintBurndownDay>();
        for (var date = sprint.StartDate; date <= lastDay; date = date.AddDays(1))
        {
            var cutoff = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            if (closedAt is { } closeTime && closeTime < cutoff)
            {
                cutoff = closeTime;
            }

            days.Add(CalculateDay(date, cutoff, countedStints, items, categoryByStatusId));
        }

        return days;
    }

    /// <summary>
    /// A value as it was just before <paramref name="cutoff"/>: the new value of the last change before
    /// it; failing that, the old value of the first change at or after it; failing that (no changes at
    /// all), <paramref name="current"/>. Changes are taken in time order; ones at the same time keep
    /// their input order.
    /// </summary>
    private static T ValueAt<T>(IEnumerable<BurndownValueChange<T>> changes, DateTime cutoff, T current)
    {
        var ordered = changes.OrderBy(c => c.At).ToList();
        if (ordered.Count == 0)
        {
            return current;
        }

        var lastBefore = ordered.LastOrDefault(c => c.At < cutoff);

        return lastBefore is not null ? lastBefore.NewValue : ordered[0].OldValue;
    }

    private static SprintBurndownDay CalculateDay(
        DateOnly date,
        DateTime cutoff,
        IReadOnlyList<SprintWorkItem> stints,
        IReadOnlyDictionary<Guid, BurndownItem> items,
        IReadOnlyDictionary<Guid, StatusCategory> categoryByStatusId)
    {
        var inScope = stints
            .Where(s => s.JoinedAt < cutoff
                && (s.LeftAt is null || s.LeftAt >= cutoff || s.ExitReason == SprintExitReason.Completed))
            .Select(s => s.WorkItemId)
            .Distinct();

        decimal scopePoints = 0;
        decimal completedPoints = 0;
        var scopeItems = 0;
        var completedItems = 0;

        foreach (var itemId in inScope)
        {
            var item = items[itemId];
            var points = ValueAt(item.PointsChanges, cutoff, item.Points) ?? 0;
            var statusId = ValueAt(item.StatusChanges, cutoff, (Guid?)item.StatusId);
            var isDone = statusId is { } id
                && categoryByStatusId.TryGetValue(id, out var category)
                && category == StatusCategory.Done;

            scopeItems++;
            scopePoints += points;

            if (isDone)
            {
                completedItems++;
                completedPoints += points;
            }
        }

        return new SprintBurndownDay(date, scopePoints, completedPoints, scopePoints - completedPoints, scopeItems, completedItems);
    }
}

/// <summary>
/// A work item's current status and points, and the recorded changes to each, as the burndown needs them.
/// </summary>
internal sealed record BurndownItem(
    Guid StatusId,
    decimal? Points,
    IReadOnlyList<BurndownValueChange<Guid?>> StatusChanges,
    IReadOnlyList<BurndownValueChange<decimal?>> PointsChanges);

/// <summary>One recorded change of a value, made at <paramref name="At"/> (UTC).</summary>
internal sealed record BurndownValueChange<T>(DateTime At, T OldValue, T NewValue);
