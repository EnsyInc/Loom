using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.Services.Implementations;

namespace EnsyInc.Loom.UnitTests.Services;

// Covers the pure carryover decisions on their own. ServiceTests drive a close end to end (done items
// stay, carryover to the next planned sprint, back to the backlog when there is none); these cover the
// selection rules the API can't set up deterministically: ties on start date (broken by creation time,
// then id) and sprints in other states being ignored.
public sealed class SprintCarryoverTests
{
    private static readonly DateTime BaseCreatedAt = new(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);

    private static Sprint CreateSprint(DateOnly startDate, SprintState state = SprintState.Planned, DateTime? createdAt = null, Guid? id = null)
        => new()
        {
            Id = id ?? Guid.NewGuid(),
            CreatedAt = createdAt ?? BaseCreatedAt,
            ProjectId = Guid.Empty,
            Name = $"Sprint-{Guid.NewGuid()}",
            StartDate = startDate,
            EndDate = startDate.AddDays(13),
            State = state,
        };

    [Fact]
    public void PickNextSprint_SeveralPlanned_PicksEarliestStartDate()
    {
        var later = CreateSprint(new DateOnly(2026, 2, 1));
        var earliest = CreateSprint(new DateOnly(2026, 1, 15));
        var latest = CreateSprint(new DateOnly(2026, 3, 1));

        var next = SprintCarryover.PickNextSprint([later, earliest, latest]);

        Assert.Equal(earliest.Id, next?.Id);
    }

    [Fact]
    public void PickNextSprint_SameStartDate_PicksEarliestCreated()
    {
        var start = new DateOnly(2026, 1, 15);
        var createdSecond = CreateSprint(start, createdAt: BaseCreatedAt.AddMinutes(5));
        var createdFirst = CreateSprint(start, createdAt: BaseCreatedAt);

        var next = SprintCarryover.PickNextSprint([createdSecond, createdFirst]);

        Assert.Equal(createdFirst.Id, next?.Id);
    }

    [Fact]
    public void PickNextSprint_SameStartDateAndCreatedAt_PicksLowestId()
    {
        var start = new DateOnly(2026, 1, 15);
        var low = CreateSprint(start, id: new Guid("00000000-0000-0000-0000-000000000001"));
        var high = CreateSprint(start, id: new Guid("00000000-0000-0000-0000-000000000002"));

        var next = SprintCarryover.PickNextSprint([high, low]);

        Assert.Equal(low.Id, next?.Id);
    }

    [Fact]
    public void PickNextSprint_EarlierSprintsActiveOrClosed_IgnoresThemAndPicksPlanned()
    {
        var active = CreateSprint(new DateOnly(2026, 1, 1), SprintState.Active);
        var closed = CreateSprint(new DateOnly(2026, 1, 2), SprintState.Closed);
        var planned = CreateSprint(new DateOnly(2026, 2, 1));

        var next = SprintCarryover.PickNextSprint([active, closed, planned]);

        Assert.Equal(planned.Id, next?.Id);
    }

    [Fact]
    public void PickNextSprint_NoPlannedSprint_ReturnsNull()
    {
        var active = CreateSprint(new DateOnly(2026, 1, 1), SprintState.Active);
        var closed = CreateSprint(new DateOnly(2026, 1, 2), SprintState.Closed);

        Assert.Null(SprintCarryover.PickNextSprint([active, closed]));
        Assert.Null(SprintCarryover.PickNextSprint([]));
    }

    [Fact]
    public void Plan_WithNextSprint_CompletesDoneItemsAndCarriesOverTheRest()
    {
        var done = Guid.NewGuid();
        var toDo = Guid.NewGuid();
        var inProgress = Guid.NewGuid();

        var plan = SprintCarryover.Plan(
            [(toDo, StatusCategory.ToDo), (done, StatusCategory.Done), (inProgress, StatusCategory.InProgress)],
            Guid.NewGuid());

        Assert.Equal([done], plan.Completed);
        Assert.Equal([toDo, inProgress], plan.CarriedOver);
        Assert.Empty(plan.ReturnedToBacklog);
    }

    [Fact]
    public void Plan_WithoutNextSprint_CompletesDoneItemsAndReturnsTheRestToBacklog()
    {
        var done = Guid.NewGuid();
        var toDo = Guid.NewGuid();
        var inProgress = Guid.NewGuid();

        var plan = SprintCarryover.Plan(
            [(toDo, StatusCategory.ToDo), (done, StatusCategory.Done), (inProgress, StatusCategory.InProgress)],
            null);

        Assert.Equal([done], plan.Completed);
        Assert.Empty(plan.CarriedOver);
        Assert.Equal([toDo, inProgress], plan.ReturnedToBacklog);
    }

    [Fact]
    public void Plan_NoItems_ReturnsEmptyPlan()
    {
        var plan = SprintCarryover.Plan([], Guid.NewGuid());

        Assert.Empty(plan.Completed);
        Assert.Empty(plan.CarriedOver);
        Assert.Empty(plan.ReturnedToBacklog);
    }
}
