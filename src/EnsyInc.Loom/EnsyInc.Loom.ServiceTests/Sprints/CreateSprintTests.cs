using System.Net;
using System.Net.Http.Json;
using System.Text;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CreateSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task CreateSprint_ValidBody_ReturnsCreatedPlannedSprintAndLocationRoundTrips()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var name = $"Sprint-{Guid.NewGuid()}";
        var request = new CreateSprintRequest(name, new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 16), 20.5m);

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{project.Id}/sprints", request, ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        TrackSprintCleanup(created.Id);
        Assert.Equal(project.Id, created.ProjectId);
        Assert.Equal(name, created.Name);
        Assert.Equal(request.StartDate, created.StartDate);
        Assert.Equal(request.EndDate, created.EndDate);
        Assert.Equal(20.5m, created.Capacity);
        Assert.Equal(SprintState.Planned, created.State);
        Assert.Null(created.StartedAt);
        Assert.Null(created.ClosedAt);

        Assert.NotNull(response.Headers.Location);
        var getResponse = await Fixture.Client.GetAsync(response.Headers.Location, ct);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(created.Id, fetched!.Id);
    }

    [Fact]
    public async Task CreateSprint_SingleDaySprintWithoutCapacity_ReturnsCreated()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        var created = await CreateSprint(project.Id, startDate: Today, endDate: Today, ct: ct);

        Assert.Equal(created.StartDate, created.EndDate);
        Assert.Null(created.Capacity);
    }

    [Fact]
    public async Task CreateSprint_EmptyName_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{project.Id}/sprints", new CreateSprintRequest(string.Empty, Today, Today, null), ct);

        await AssertValidationError(response, "Name", ct);
    }

    [Fact]
    public async Task CreateSprint_NameLongerThanMaximum_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{project.Id}/sprints", new CreateSprintRequest(new string('a', 257), Today, Today, null), ct);

        await AssertValidationError(response, "Name", ct);
    }

    [Fact]
    public async Task CreateSprint_EndDateBeforeStartDate_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{project.Id}/sprints", new CreateSprintRequest($"Sprint-{Guid.NewGuid()}", Today, Today.AddDays(-1), null), ct);

        await AssertValidationError(response, "EndDate", ct);
    }

    [Fact]
    public async Task CreateSprint_NegativeCapacity_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{project.Id}/sprints", new CreateSprintRequest($"Sprint-{Guid.NewGuid()}", Today, Today, -1m), ct);

        await AssertValidationError(response, "Capacity", ct);
    }

    [Fact]
    public async Task CreateSprint_MissingStartDate_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        using var content = new StringContent($$"""{ "name": "Sprint-{{Guid.NewGuid()}}", "endDate": "2026-01-16" }""", Encoding.UTF8, "application/json");

        var response = await Fixture.Client.PostAsync($"/projects/{project.Id}/sprints", content, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateSprint_UnknownProject_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{Guid.NewGuid()}/sprints", new CreateSprintRequest($"Sprint-{Guid.NewGuid()}", Today, Today, null), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ProjectNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateSprint_DuplicateNameInProject_ReturnsConflictWithExistingId()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var existing = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{project.Id}/sprints", new CreateSprintRequest(existing.Name, Today, Today, null), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNameAlreadyExists", error!.ErrorCode);
        Assert.Equal(existing.Id.ToString(), error.Parameters["ExistingSprintId"]);
    }

    [Fact]
    public async Task CreateSprint_SameNameInAnotherProject_ReturnsCreated()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var second = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var existing = await CreateSprint(first.Id, ct: ct);

        var created = await CreateSprint(second.Id, name: existing.Name, ct: ct);

        Assert.Equal(second.Id, created.ProjectId);
    }

    [Fact]
    public async Task CreateSprint_NameOfDeletedSprint_ReturnsCreated()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var deleted = await CreateSprint(project.Id, ct: ct);
        var deleteResponse = await Fixture.Client.DeleteAsync($"/sprints/{deleted.Id}", ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var created = await CreateSprint(project.Id, name: deleted.Name, ct: ct);

        Assert.NotEqual(deleted.Id, created.Id);
    }

    [Fact]
    public async Task CreateSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, $"/projects/{Guid.NewGuid()}/sprints", ct);
    }

    private static async Task AssertValidationError(HttpResponseMessage response, string property, CancellationToken ct)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains(property, error.Parameters.Keys);
    }
}
