using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetWorkItemSprintsTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task GetWorkItemSprints_SeveralStints_ReturnsEachInJoinOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var next = await CreateSprint(project.Id, startDate: Today.AddDays(14), ct: ct);
        var later = await CreateSprint(project.Id, startDate: Today.AddDays(28), ct: ct);
        await StartSprint(sprint.Id, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Wandering", ct: ct);
        await MoveToSprint(item.Id, later.Id, ct);
        await MoveToSprint(item.Id, sprint.Id, ct);
        await CloseSprint(sprint.Id, ct);

        var response = await Fixture.Client.GetAsync($"/work-items/{item.Id}/sprints", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stints = (await response.Content.ReadFromJsonAsync<GetWorkItemSprintsResponse>(ApiFixture.JsonOptions, ct))!.Sprints.ToList();
        Assert.Equal([later.Id, sprint.Id, next.Id], stints.Select(s => s.SprintId));
        Assert.Equal([later.Name, sprint.Name, next.Name], stints.Select(s => s.SprintName));
        Assert.Equal([SprintExitReason.Removed, SprintExitReason.CarriedOver, null], stints.Select(s => s.ExitReason));
        Assert.All(stints[..2], s => Assert.NotNull(s.LeftAt));
        Assert.Null(stints[2].LeftAt);
        Assert.Equal([null, null, sprint.Id], stints.Select(s => s.CarriedOverFromSprintId));
    }

    [Fact]
    public async Task GetWorkItemSprints_ItemNeverInASprint_ReturnsEmptyList()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Backlog only", ct: ct);

        Assert.Empty(await GetWorkItemSprints(item.Id, ct));
    }

    [Fact]
    public async Task GetWorkItemSprints_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/work-items/{Guid.NewGuid()}/sprints", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetWorkItemSprints_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/work-items/{Guid.NewGuid()}/sprints", ct);
    }
}
