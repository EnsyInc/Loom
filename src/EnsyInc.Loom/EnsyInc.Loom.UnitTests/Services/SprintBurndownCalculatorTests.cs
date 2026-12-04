using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.Services.Implementations;

namespace EnsyInc.Loom.UnitTests.Services;

// Covers the burndown calculation on its own. ServiceTests drive the endpoint for what the API can set up
// within a single day (a planned sprint, an active sprint on its first day, a sprint closed today); these
// cover what needs time to pass: several days, status and points changing between them, items joining or
// leaving mid-sprint, and the close cutoff.
public sealed class SprintBurndownCalculatorTests
{
    private static readonly Guid ToDo = Guid.NewGuid();
    private static readonly Guid Done = Guid.NewGuid();

    private static readonly Dictionary<Guid, StatusCategory> Categories = new()
    {
        [ToDo] = StatusCategory.ToDo,
        [Done] = StatusCategory.Done,
    };

    private static readonly DateOnly Day1 = new(2026, 3, 2);

    private static DateTime At(int day, int hour) => Day1.AddDays(day - 1).ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Utc);

    private static Sprint CreateSprint(SprintState state = SprintState.Active, DateOnly? endDate = null, DateTime? closedAt = null)
        => new()
        {
            Id = Guid.NewGuid(),
            ProjectId = Guid.Empty,
            Name = "Sprint",
            StartDate = Day1,
            EndDate = endDate ?? Day1.AddDays(13),
            State = state,
            ClosedAt = closedAt,
        };

    private static SprintWorkItem Stint(Sprint sprint, Guid itemId, DateTime joinedAt, DateTime? leftAt = null, SprintExitReason? reason = null)
        => new()
        {
            Id = Guid.NewGuid(),
            SprintId = sprint.Id,
            WorkItemId = itemId,
            JoinedAt = joinedAt,
            LeftAt = leftAt,
            ExitReason = reason,
        };

    private static BurndownItem Item(
        Guid statusId,
        decimal? points,
        IReadOnlyList<BurndownValueChange<Guid?>>? statusChanges = null,
        IReadOnlyList<BurndownValueChange<decimal?>>? pointsChanges = null)
        => new(statusId, points, statusChanges ?? [], pointsChanges ?? []);

    [Fact]
    public void Calculate_StatusAndPointsChangingOverDays_ReconstructsEachDayFromHistory()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();
        // Points 3 → 5 on day 2 (no creation change: day 1 reads the old value of the first change);
        // created To Do before the sprint, done on day 3.
        var item = Item(
            Done,
            5,
            statusChanges: [new(At(0, 9), null, ToDo), new(At(3, 12), ToDo, Done)],
            pointsChanges: [new(At(2, 10), 3, 5)]);

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, itemId, At(0, 10))],
            new Dictionary<Guid, BurndownItem> { [itemId] = item },
            Categories,
            today: Day1.AddDays(2));

        Assert.Equal(
            [
                new SprintBurndownDay(Day1, 3, 0, 3, 1, 0),
                new SprintBurndownDay(Day1.AddDays(1), 5, 0, 5, 1, 0),
                new SprintBurndownDay(Day1.AddDays(2), 5, 5, 0, 1, 1),
            ],
            days);
    }

    [Fact]
    public void Calculate_ActiveSprintPastItsEndDate_StopsAtEndDate()
    {
        var sprint = CreateSprint(endDate: Day1.AddDays(1));

        var days = SprintBurndownCalculator.Calculate(sprint, [], new Dictionary<Guid, BurndownItem>(), Categories, today: Day1.AddDays(5));

        Assert.Equal([Day1, Day1.AddDays(1)], days.Select(d => d.Date));
    }

    [Fact]
    public void Calculate_ItemJoiningMidSprint_CountsFromTheDayItJoined()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, itemId, At(2, 15))],
            new Dictionary<Guid, BurndownItem> { [itemId] = Item(ToDo, 2) },
            Categories,
            today: Day1.AddDays(2));

        Assert.Equal([0, 1, 1], days.Select(d => d.ScopeItems));
        Assert.Equal([0m, 2m, 2m], days.Select(d => d.ScopePoints));
    }

    [Fact]
    public void Calculate_ItemRemovedMidSprint_DropsOutFromTheDayItLeft()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, itemId, At(0, 10), leftAt: At(2, 10), reason: SprintExitReason.Removed)],
            new Dictionary<Guid, BurndownItem> { [itemId] = Item(ToDo, 2) },
            Categories,
            today: Day1.AddDays(2));

        Assert.Equal([1, 0, 0], days.Select(d => d.ScopeItems));
        Assert.Equal([2m, 0m, 0m], days.Select(d => d.RemainingPoints));
    }

    [Fact]
    public void Calculate_ItemWithSeveralStints_CountsOnce()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [
                Stint(sprint, itemId, At(1, 9), leftAt: At(1, 10), reason: SprintExitReason.Removed),
                Stint(sprint, itemId, At(1, 11)),
            ],
            new Dictionary<Guid, BurndownItem> { [itemId] = Item(ToDo, 3) },
            Categories,
            today: Day1);

        var day = Assert.Single(days);
        Assert.Equal(1, day.ScopeItems);
        Assert.Equal(3m, day.ScopePoints);
    }

    [Fact]
    public void Calculate_ClosedSprint_EndsAtCloseTimeAndKeepsCompletedItems()
    {
        var closedAt = At(3, 12);
        var sprint = CreateSprint(SprintState.Closed, closedAt: closedAt);
        var completedId = Guid.NewGuid();
        var carriedOverId = Guid.NewGuid();
        // Done on day 2, then reopened after the close: the close-day figure must still count it as done.
        var completed = Item(
            ToDo,
            5,
            statusChanges: [new(At(0, 9), null, ToDo), new(At(2, 9), ToDo, Done), new(At(4, 9), Done, ToDo)]);
        // Finished after the close, in the next sprint: still not done as of the close.
        var carriedOver = Item(Done, 3, statusChanges: [new(At(0, 9), null, ToDo), new(At(4, 9), ToDo, Done)]);

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [
                Stint(sprint, completedId, At(0, 10), leftAt: closedAt, reason: SprintExitReason.Completed),
                Stint(sprint, carriedOverId, At(0, 10), leftAt: closedAt, reason: SprintExitReason.CarriedOver),
            ],
            new Dictionary<Guid, BurndownItem> { [completedId] = completed, [carriedOverId] = carriedOver },
            Categories,
            today: Day1.AddDays(5));

        Assert.Equal(
            [
                new SprintBurndownDay(Day1, 8, 0, 8, 2, 0),
                new SprintBurndownDay(Day1.AddDays(1), 8, 5, 3, 2, 1),
                new SprintBurndownDay(Day1.AddDays(2), 8, 5, 3, 2, 1),
            ],
            days);
    }

    [Fact]
    public void Calculate_CompletedStintEndedBeforeCutoff_StaysInScope()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, itemId, At(0, 10), leftAt: At(1, 12), reason: SprintExitReason.Completed)],
            new Dictionary<Guid, BurndownItem> { [itemId] = Item(Done, 2) },
            Categories,
            today: Day1.AddDays(1));

        Assert.Equal([1, 1], days.Select(d => d.CompletedItems));
    }

    [Fact]
    public void Calculate_ItemWithoutPoints_CountsAsZeroPoints()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, itemId, At(0, 10))],
            new Dictionary<Guid, BurndownItem> { [itemId] = Item(ToDo, null) },
            Categories,
            today: Day1);

        Assert.Equal(new SprintBurndownDay(Day1, 0, 0, 0, 1, 0), Assert.Single(days));
    }

    [Fact]
    public void Calculate_ItemWithoutHistory_UsesCurrentValues()
    {
        var sprint = CreateSprint();
        var itemId = Guid.NewGuid();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, itemId, At(0, 10))],
            new Dictionary<Guid, BurndownItem> { [itemId] = Item(Done, 4) },
            Categories,
            today: Day1);

        Assert.Equal(new SprintBurndownDay(Day1, 4, 4, 0, 1, 1), Assert.Single(days));
    }

    [Fact]
    public void Calculate_StintOfMissingItem_IsIgnored()
    {
        var sprint = CreateSprint();

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            [Stint(sprint, Guid.NewGuid(), At(0, 10))],
            new Dictionary<Guid, BurndownItem>(),
            Categories,
            today: Day1);

        Assert.Equal(new SprintBurndownDay(Day1, 0, 0, 0, 0, 0), Assert.Single(days));
    }
}
