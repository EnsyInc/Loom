using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSprintsTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task GetSprints_ExistingProject_ReturnsItsSprintsOrderedByStartDateThenName()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var other = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var laterB = await CreateSprint(project.Id, name: "B", startDate: Today.AddDays(14), ct: ct);
        var laterA = await CreateSprint(project.Id, name: "A", startDate: Today.AddDays(14), ct: ct);
        var earliest = await CreateSprint(project.Id, name: "C", startDate: Today, ct: ct);
        await CreateSprint(other.Id, ct: ct);

        var sprints = await GetSprints(project.Id, ct);

        Assert.Equal([earliest.Id, laterA.Id, laterB.Id], sprints.Select(s => s.Id));
    }

    [Fact]
    public async Task GetSprints_ProjectWithoutSprints_ReturnsEmptyList()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        Assert.Empty(await GetSprints(project.Id, ct));
    }

    [Fact]
    public async Task GetSprints_DeletedSprint_IsNotListed()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var kept = await CreateSprint(project.Id, ct: ct);
        var deleted = await CreateSprint(project.Id, ct: ct);
        await Fixture.Client.DeleteAsync($"/sprints/{deleted.Id}", ct);

        var sprints = await GetSprints(project.Id, ct);

        Assert.Equal([kept.Id], sprints.Select(s => s.Id));
    }

    [Fact]
    public async Task GetSprints_UnknownProject_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/projects/{Guid.NewGuid()}/sprints", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ProjectNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetSprints_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/projects/{Guid.NewGuid()}/sprints", ct);
    }
}
