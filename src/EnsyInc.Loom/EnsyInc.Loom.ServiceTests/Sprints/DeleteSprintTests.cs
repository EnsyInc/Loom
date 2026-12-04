using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteSprint_PlannedSprint_ReturnsNoContentAndGetReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Fixture.Client.GetAsync($"/sprints/{sprint.Id}", ct)).StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_ActiveSprint_ReturnsNoContentAndAnotherSprintCanStart()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var active = await CreateSprint(project.Id, ct: ct);
        await StartSprint(active.Id, ct);
        var next = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/sprints/{active.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Fixture.Client.PostAsync($"/sprints/{next.Id}/start", null, ct)).StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_ClosedSprint_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        await CloseSprint(sprint.Id, ct);

        var response = await Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintClosed", error!.ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await Fixture.Client.GetAsync($"/sprints/{sprint.Id}", ct)).StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_SprintHasItems_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await MoveToSprint(item.Id, sprint.Id, ct);

        var response = await Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintHasItems", error!.ErrorCode);
        Assert.Equal(HttpStatusCode.OK, (await Fixture.Client.GetAsync($"/sprints/{sprint.Id}", ct)).StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_ItsItemsMovedOut_ReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var moved = await CreateWorkItem(project.Id, type.Id, "Moved out", ct: ct);
        var deleted = await CreateWorkItem(project.Id, type.Id, "Deleted", ct: ct);
        await MoveToSprint(moved.Id, sprint.Id, ct);
        await MoveToSprint(deleted.Id, sprint.Id, ct);
        await MoveToSprint(moved.Id, null, ct);
        await Fixture.Client.DeleteAsync($"/work-items/{deleted.Id}", ct);

        var response = await Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_CalledTwice_BothReturnNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var first = await Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", ct);
        var second = await Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_NonexistentId_ReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.DeleteAsync($"/sprints/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/sprints/{Guid.NewGuid()}", ct);
    }
}
