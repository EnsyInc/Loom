using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSprintItemsTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task GetSprintItems_CurrentAndMovedOutItems_ReturnsCurrentAndPastStintsInJoinOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, toDo, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var other = await CreateSprint(project.Id, ct: ct);
        var movedOut = await CreateWorkItem(project.Id, type.Id, "Moved out", points: 3, ct: ct);
        var staying = await CreateWorkItem(project.Id, type.Id, "Staying", ct: ct);
        await MoveToSprint(movedOut.Id, sprint.Id, ct);
        await MoveToSprint(staying.Id, sprint.Id, ct);
        await MoveToSprint(movedOut.Id, other.Id, ct);

        var response = await Fixture.Client.GetAsync($"/sprints/{sprint.Id}/items", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = (await response.Content.ReadFromJsonAsync<GetSprintItemsResponse>(ApiFixture.JsonOptions, ct))!.Items.ToList();
        Assert.Equal([movedOut.Id, staying.Id], items.Select(i => i.WorkItemId));

        var past = items[0];
        Assert.Equal(movedOut.Key, past.Key);
        Assert.Equal("Moved out", past.Title);
        Assert.Equal(toDo.Id, past.StatusId);
        Assert.Equal(3m, past.Points);
        Assert.NotNull(past.LeftAt);
        Assert.Equal(SprintExitReason.Removed, past.ExitReason);
        Assert.Null(past.CarriedOverFromSprintId);
        Assert.False(past.IsCurrent);

        var current = items[1];
        Assert.Null(current.LeftAt);
        Assert.Null(current.ExitReason);
        Assert.True(current.IsCurrent);

        var otherItem = Assert.Single(await GetSprintItems(other.Id, ct));
        Assert.Equal(movedOut.Id, otherItem.WorkItemId);
        Assert.True(otherItem.IsCurrent);
    }

    [Fact]
    public async Task GetSprintItems_AfterCloseWithCarryover_EndsStintsAndOpensCarriedOverOnesInNextSprint()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, done) = await CreateReadyProjectAndTypeWithDone(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var next = await CreateSprint(project.Id, startDate: Today.AddDays(14), ct: ct);
        await StartSprint(sprint.Id, ct);
        var finished = await CreateWorkItem(project.Id, type.Id, "Finished", ct: ct);
        var unfinished = await CreateWorkItem(project.Id, type.Id, "Unfinished", ct: ct);
        await MoveToSprint(finished.Id, sprint.Id, ct);
        await MoveToSprint(unfinished.Id, sprint.Id, ct);
        await TransitionStatus(finished.Id, done.Id, ct);
        await CloseSprint(sprint.Id, ct);
        var closedAt = (await Fixture.Client.GetFromJsonAsync<GetSprintResponse>($"/sprints/{sprint.Id}", ApiFixture.JsonOptions, ct))!.ClosedAt;

        var items = await GetSprintItems(sprint.Id, ct);

        var completedStint = Assert.Single(items, i => i.WorkItemId == finished.Id);
        Assert.Equal(SprintExitReason.Completed, completedStint.ExitReason);
        Assert.Equal(closedAt, completedStint.LeftAt);
        Assert.False(completedStint.IsCurrent);

        var carriedStint = Assert.Single(items, i => i.WorkItemId == unfinished.Id);
        Assert.Equal(SprintExitReason.CarriedOver, carriedStint.ExitReason);
        Assert.Equal(closedAt, carriedStint.LeftAt);
        Assert.False(carriedStint.IsCurrent);

        var nextStint = Assert.Single(await GetSprintItems(next.Id, ct));
        Assert.Equal(unfinished.Id, nextStint.WorkItemId);
        Assert.Equal(sprint.Id, nextStint.CarriedOverFromSprintId);
        Assert.True(nextStint.IsCurrent);
    }

    [Fact]
    public async Task GetSprintItems_DeletedItem_IsLeftOut()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var deleted = await CreateWorkItem(project.Id, type.Id, "Deleted", ct: ct);
        var kept = await CreateWorkItem(project.Id, type.Id, "Kept", ct: ct);
        await MoveToSprint(deleted.Id, sprint.Id, ct);
        await MoveToSprint(kept.Id, sprint.Id, ct);
        (await Fixture.Client.DeleteAsync($"/work-items/{deleted.Id}", ct)).EnsureSuccessStatusCode();

        var items = await GetSprintItems(sprint.Id, ct);

        Assert.Equal([kept.Id], items.Select(i => i.WorkItemId));
    }

    [Fact]
    public async Task GetSprintItems_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/sprints/{Guid.NewGuid()}/items", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetSprintItems_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/sprints/{Guid.NewGuid()}/items", ct);
    }
}
