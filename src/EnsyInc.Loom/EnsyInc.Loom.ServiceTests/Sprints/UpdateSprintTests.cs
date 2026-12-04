using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class UpdateSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task UpdateSprint_PlannedSprint_ReturnsUpdatedSprintAndPersists()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, capacity: 10m, ct: ct);
        var request = new UpdateSprintRequest($"Renamed-{Guid.NewGuid()}", Today.AddDays(1), Today.AddDays(8), null);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", request, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(request.Name, updated.Name);
        Assert.Equal(request.StartDate, updated.StartDate);
        Assert.Equal(request.EndDate, updated.EndDate);
        Assert.Null(updated.Capacity);
        Assert.Equal(SprintState.Planned, updated.State);

        var fetched = (await Fixture.Client.GetFromJsonAsync<GetSprintResponse>($"/sprints/{sprint.Id}", ApiFixture.JsonOptions, ct))!;
        Assert.Equal(request.Name, fetched.Name);
        Assert.Equal(request.StartDate, fetched.StartDate);
        Assert.Equal(request.EndDate, fetched.EndDate);
        Assert.Null(fetched.Capacity);
    }

    [Fact]
    public async Task UpdateSprint_ActiveSprint_ReturnsUpdatedSprintAndStaysActive()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        var request = new UpdateSprintRequest(sprint.Name, sprint.StartDate, sprint.EndDate.AddDays(3), 8m);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", request, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(request.EndDate, updated.EndDate);
        Assert.Equal(8m, updated.Capacity);
        Assert.Equal(SprintState.Active, updated.State);
        Assert.NotNull(updated.StartedAt);
    }

    [Fact]
    public async Task UpdateSprint_EmptyName_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", new UpdateSprintRequest(string.Empty, Today, Today, null), ct);

        await AssertValidationError(response, "Name", ct);
    }

    [Fact]
    public async Task UpdateSprint_EndDateBeforeStartDate_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", new UpdateSprintRequest(sprint.Name, Today, Today.AddDays(-1), null), ct);

        await AssertValidationError(response, "EndDate", ct);
    }

    [Fact]
    public async Task UpdateSprint_NegativeCapacity_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", new UpdateSprintRequest(sprint.Name, Today, Today, -0.5m), ct);

        await AssertValidationError(response, "Capacity", ct);
    }

    [Fact]
    public async Task UpdateSprint_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{Guid.NewGuid()}", new UpdateSprintRequest($"Sprint-{Guid.NewGuid()}", Today, Today, null), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task UpdateSprint_ClosedSprint_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        await CloseSprint(sprint.Id, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", new UpdateSprintRequest($"Renamed-{Guid.NewGuid()}", sprint.StartDate, sprint.EndDate, null), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintClosed", error!.ErrorCode);

        var fetched = (await Fixture.Client.GetFromJsonAsync<GetSprintResponse>($"/sprints/{sprint.Id}", ApiFixture.JsonOptions, ct))!;
        Assert.Equal(sprint.Name, fetched.Name);
    }

    [Fact]
    public async Task UpdateSprint_NameOfAnotherSprintInProject_ReturnsConflictWithExistingId()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var existing = await CreateSprint(project.Id, ct: ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/sprints/{sprint.Id}", new UpdateSprintRequest(existing.Name, sprint.StartDate, sprint.EndDate, null), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNameAlreadyExists", error!.ErrorCode);
        Assert.Equal(existing.Id.ToString(), error.Parameters["ExistingSprintId"]);
    }

    [Fact]
    public async Task UpdateSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/sprints/{Guid.NewGuid()}", ct);
    }

    private static async Task AssertValidationError(HttpResponseMessage response, string property, CancellationToken ct)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains(property, error.Parameters.Keys);
    }
}
