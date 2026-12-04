using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSprintBurndownTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task GetBurndown_PlannedSprint_ReturnsNoDays()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, capacity: 20, ct: ct);

        var burndown = await GetBurndown(sprint.Id, ct);

        Assert.Equal(sprint.Id, burndown.SprintId);
        Assert.Equal(20m, burndown.Capacity);
        Assert.Empty(burndown.Days);
    }

    [Fact]
    public async Task GetBurndown_ActiveSprintWithDoneAndUnfinishedItems_ReturnsTodayWithTheirPoints()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, done) = await CreateReadyProjectAndTypeWithDone(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        var finished = await CreateWorkItem(project.Id, type.Id, "Finished", points: 3, ct: ct);
        var unfinished = await CreateWorkItem(project.Id, type.Id, "Unfinished", points: 5, ct: ct);
        await MoveToSprint(finished.Id, sprint.Id, ct);
        await MoveToSprint(unfinished.Id, sprint.Id, ct);
        await TransitionStatus(finished.Id, done.Id, ct);

        var burndown = await GetBurndown(sprint.Id, ct);

        var day = Assert.Single(burndown.Days);
        Assert.Equal(Today, day.Date);
        Assert.Equal(8m, day.ScopePoints);
        Assert.Equal(3m, day.CompletedPoints);
        Assert.Equal(5m, day.RemainingPoints);
        Assert.Equal(2, day.ScopeItems);
        Assert.Equal(1, day.CompletedItems);
    }

    [Fact]
    public async Task GetBurndown_ClosedSprint_EndsOnItsCloseDate()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, done) = await CreateReadyProjectAndTypeWithDone(ct);
        var sprint = await CreateSprint(project.Id, startDate: Today.AddDays(-2), endDate: Today.AddDays(10), ct: ct);
        await StartSprint(sprint.Id, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Finished", points: 2, ct: ct);
        await MoveToSprint(item.Id, sprint.Id, ct);
        await TransitionStatus(item.Id, done.Id, ct);
        var closed = await CloseSprint(sprint.Id, ct);
        var closeDate = DateOnly.FromDateTime(closed.Sprint.ClosedAt!.Value);

        var burndown = await GetBurndown(sprint.Id, ct);

        Assert.Equal(sprint.StartDate, burndown.Days.First().Date);
        Assert.Equal(closeDate, burndown.Days.Last().Date);
        Assert.Equal(closeDate.DayNumber - sprint.StartDate.DayNumber + 1, burndown.Days.Count());
        // The item joined on the close date, so only that day has it in scope, as done.
        Assert.All(burndown.Days.SkipLast(1), d => Assert.Equal(0, d.ScopeItems));
        var lastDay = burndown.Days.Last();
        Assert.Equal(2m, lastDay.ScopePoints);
        Assert.Equal(2m, lastDay.CompletedPoints);
        Assert.Equal(1, lastDay.CompletedItems);
    }

    [Fact]
    public async Task GetBurndown_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/sprints/{Guid.NewGuid()}/burndown", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetBurndown_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/sprints/{Guid.NewGuid()}/burndown", ct);
    }

    private async Task<GetSprintBurndownResponse> GetBurndown(Guid sprintId, CancellationToken ct)
    {
        var response = await Fixture.Client.GetAsync($"/sprints/{sprintId}/burndown", ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<GetSprintBurndownResponse>(ApiFixture.JsonOptions, ct))!;
    }
}
