using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task GetSprint_ExistingId_ReturnsSprint()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var created = await CreateSprint(project.Id, capacity: 13m, ct: ct);

        var response = await Fixture.Client.GetAsync($"/sprints/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(created.Name, fetched.Name);
        Assert.Equal(created.StartDate, fetched.StartDate);
        Assert.Equal(created.EndDate, fetched.EndDate);
        Assert.Equal(13m, fetched.Capacity);
        Assert.Equal(SprintState.Planned, fetched.State);
    }

    [Fact]
    public async Task GetSprint_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/sprints/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetSprint_OwningProjectDeleted_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var planned = await CreateSprint(project.Id, ct: ct);
        var active = await CreateSprint(project.Id, ct: ct);
        await StartSprint(active.Id, ct);

        var deleteResponse = await Fixture.Client.DeleteAsync($"/projects/{project.Id}", ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Fixture.Client.GetAsync($"/sprints/{planned.Id}", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Fixture.Client.GetAsync($"/sprints/{active.Id}", ct)).StatusCode);
    }

    [Fact]
    public async Task GetSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/sprints/{Guid.NewGuid()}", ct);
    }
}
