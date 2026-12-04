using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CloseSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task CloseSprint_ActiveSprint_ReturnsClosedSprintAndPersists()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/close", null, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var closed = (await response.Content.ReadFromJsonAsync<CloseSprintResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(sprint.Id, closed.Sprint.Id);
        Assert.Equal(SprintState.Closed, closed.Sprint.State);
        Assert.NotNull(closed.Sprint.ClosedAt);
        Assert.Empty(closed.CompletedItemIds);
        Assert.Empty(closed.CarriedOverItemIds);
        Assert.Empty(closed.ReturnedToBacklogItemIds);

        var fetched = (await Fixture.Client.GetFromJsonAsync<GetSprintResponse>($"/sprints/{sprint.Id}", ApiFixture.JsonOptions, ct))!;
        Assert.Equal(SprintState.Closed, fetched.State);
        Assert.NotNull(fetched.ClosedAt);
    }

    [Fact]
    public async Task CloseSprint_DoneItem_StaysInClosedSprint()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, done) = await CreateReadyProjectAndTypeWithDone(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await CreateSprint(project.Id, startDate: Today.AddDays(14), ct: ct);
        await StartSprint(sprint.Id, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Finished", ct: ct);
        await MoveToSprint(item.Id, sprint.Id, ct);
        await TransitionStatus(item.Id, done.Id, ct);
        var revisionsBefore = (await GetHistory(item.Id, ct)).Count;

        var closed = await CloseSprint(sprint.Id, ct);

        Assert.Equal([item.Id], closed.CompletedItemIds);
        Assert.Empty(closed.CarriedOverItemIds);
        Assert.Empty(closed.ReturnedToBacklogItemIds);
        Assert.Equal(sprint.Id, (await GetWorkItem(item.Id, ct)).SprintId);
        Assert.Equal(revisionsBefore, (await GetHistory(item.Id, ct)).Count);
    }

    [Fact]
    public async Task CloseSprint_UnfinishedItemWithPlannedSprints_CarriesItOverToEarliestPlannedSprint()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        // Created first but starts later, so creation order can't be what picks the target.
        await CreateSprint(project.Id, startDate: Today.AddDays(28), ct: ct);
        var next = await CreateSprint(project.Id, startDate: Today.AddDays(14), ct: ct);
        await StartSprint(sprint.Id, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Unfinished", ct: ct);
        await MoveToSprint(item.Id, sprint.Id, ct);

        var closed = await CloseSprint(sprint.Id, ct);

        Assert.Equal(next.Id, closed.CarriedOverToSprintId);
        Assert.Equal([item.Id], closed.CarriedOverItemIds);
        Assert.Empty(closed.CompletedItemIds);
        Assert.Empty(closed.ReturnedToBacklogItemIds);
        Assert.Equal(next.Id, (await GetWorkItem(item.Id, ct)).SprintId);

        var change = await GetLatestSprintChange(item.Id, ct);
        Assert.Equal(sprint.Id, change.OldRefId);
        Assert.Equal(sprint.Name, change.OldValue);
        Assert.Equal(next.Id, change.NewRefId);
        Assert.Equal(next.Name, change.NewValue);
    }

    [Fact]
    public async Task CloseSprint_UnfinishedItemWithoutPlannedSprint_ReturnsItToBacklog()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, inProgress) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        var toDoItem = await CreateWorkItem(project.Id, type.Id, "Not started", ct: ct);
        var inProgressItem = await CreateWorkItem(project.Id, type.Id, "Started", ct: ct);
        await MoveToSprint(toDoItem.Id, sprint.Id, ct);
        await MoveToSprint(inProgressItem.Id, sprint.Id, ct);
        await TransitionStatus(inProgressItem.Id, inProgress.Id, ct);

        var closed = await CloseSprint(sprint.Id, ct);

        Assert.Null(closed.CarriedOverToSprintId);
        Assert.Equal(new[] { toDoItem.Id, inProgressItem.Id }.Order(), closed.ReturnedToBacklogItemIds.Order());
        Assert.Empty(closed.CompletedItemIds);
        Assert.Empty(closed.CarriedOverItemIds);
        Assert.All(await GetSprintItems(sprint.Id, ct), i => Assert.Equal(SprintExitReason.ReturnedToBacklog, i.ExitReason));

        foreach (var itemId in new[] { toDoItem.Id, inProgressItem.Id })
        {
            Assert.Null((await GetWorkItem(itemId, ct)).SprintId);

            var change = await GetLatestSprintChange(itemId, ct);
            Assert.Equal(sprint.Id, change.OldRefId);
            Assert.Equal(sprint.Name, change.OldValue);
            Assert.Null(change.NewRefId);
            Assert.Null(change.NewValue);
        }
    }

    [Fact]
    public async Task CloseSprint_PlannedSprint_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/close", null, ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotActive", error!.ErrorCode);
    }

    [Fact]
    public async Task CloseSprint_AlreadyClosed_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        await CloseSprint(sprint.Id, ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/close", null, ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotActive", error!.ErrorCode);
    }

    [Fact]
    public async Task CloseSprint_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PostAsync($"/sprints/{Guid.NewGuid()}/close", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CloseSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, $"/sprints/{Guid.NewGuid()}/close", ct);
    }
}
