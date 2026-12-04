using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class StartSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task StartSprint_PlannedSprint_ReturnsActiveSprintAndPersists()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/start", null, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var started = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(SprintState.Active, started.State);
        Assert.NotNull(started.StartedAt);

        var fetched = (await Fixture.Client.GetFromJsonAsync<GetSprintResponse>($"/sprints/{sprint.Id}", ApiFixture.JsonOptions, ct))!;
        Assert.Equal(SprintState.Active, fetched.State);
        Assert.NotNull(fetched.StartedAt);
    }

    [Fact]
    public async Task StartSprint_ActiveSprintInAnotherProject_ReturnsOk()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var second = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        await StartSprint((await CreateSprint(first.Id, ct: ct)).Id, ct);
        var sprint = await CreateSprint(second.Id, ct: ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/start", null, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StartSprint_AlreadyActive_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/start", null, ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotPlanned", error!.ErrorCode);
    }

    [Fact]
    public async Task StartSprint_ProjectHasActiveSprint_ReturnsConflictWithActiveSprintId()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var active = await CreateSprint(project.Id, ct: ct);
        await StartSprint(active.Id, ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PostAsync($"/sprints/{sprint.Id}/start", null, ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ActiveSprintExists", error!.ErrorCode);
        Assert.Equal(active.Id.ToString(), error.Parameters["ActiveSprintId"]);

        var fetched = (await Fixture.Client.GetFromJsonAsync<GetSprintResponse>($"/sprints/{sprint.Id}", ApiFixture.JsonOptions, ct))!;
        Assert.Equal(SprintState.Planned, fetched.State);
    }

    [Fact]
    public async Task StartSprint_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PostAsync($"/sprints/{Guid.NewGuid()}/start", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task StartSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, $"/sprints/{Guid.NewGuid()}/start", ct);
    }
}
