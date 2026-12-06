using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Who can see and change sprints: any member of the sprint's project can read it, its items, its burndown and a
/// work item's sprints; Contributors and Admins can create, update, delete, start and close sprints; to anyone else
/// they don't exist.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class SprintsPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task ReadSprints_ByRole_VisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var sprint = await CreateSprint(s.Project.Id, ct);

        await AssertError(await Send(HttpMethod.Get, $"/projects/{s.Project.Id}/sprints", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        await AssertError(await Send(HttpMethod.Get, $"/sprints/{sprint.Id}", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);
        await AssertError(await Send(HttpMethod.Get, $"/sprints/{sprint.Id}/items", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);
        await AssertError(await Send(HttpMethod.Get, $"/sprints/{sprint.Id}/burndown", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);
        await AssertError(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}/sprints", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);

        var sprints = await ReadAs<GetSprintsResponse>(await Send(HttpMethod.Get, $"/projects/{s.Project.Id}/sprints", null, s.Viewer.Token, ct), ct);
        Assert.Equal([sprint.Id], sprints.Sprints.Select(x => x.Id));
        var seen = await ReadAs<GetSprintResponse>(await Send(HttpMethod.Get, $"/sprints/{sprint.Id}", null, s.Viewer.Token, ct), ct);
        Assert.Equal(sprint.Id, seen.Id);
        await AssertStatus(await Send(HttpMethod.Get, $"/sprints/{sprint.Id}/items", null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
        await AssertStatus(await Send(HttpMethod.Get, $"/sprints/{sprint.Id}/burndown", null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
        await AssertStatus(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}/sprints", null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
    }

    [Fact]
    public async Task CreateSprint_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/projects/{s.Project.Id}/sprints";
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var request = new CreateSprintRequest($"Sprint-{Guid.NewGuid()}", today, today.AddDays(13), null);

        await AssertError(await Send(HttpMethod.Post, url, request, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Post, url, request, s.Viewer.Token, ct), ct);

        var response = await Send(HttpMethod.Post, url, request, s.Contributor.Token, ct);
        await AssertStatus(response, HttpStatusCode.Created, ct);
        var created = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/sprints/{created.Id}", c));
        Assert.Equal(s.Project.Id, created.ProjectId);
    }

    [Fact]
    public async Task UpdateSprint_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var sprint = await CreateSprint(s.Project.Id, ct);
        var url = $"/sprints/{sprint.Id}";
        var request = new UpdateSprintRequest($"Renamed-{Guid.NewGuid()}", sprint.StartDate, sprint.EndDate, 10);

        await AssertError(await Send(HttpMethod.Put, url, request, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Put, url, request, s.Viewer.Token, ct), ct);
        var updated = await ReadAs<GetSprintResponse>(await Send(HttpMethod.Put, url, request, s.Contributor.Token, ct), ct);
        Assert.Equal(request.Name, updated.Name);
    }

    [Fact]
    public async Task StartAndCloseSprint_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var sprint = await CreateSprint(s.Project.Id, ct);
        var startUrl = $"/sprints/{sprint.Id}/start";
        var closeUrl = $"/sprints/{sprint.Id}/close";

        await AssertError(await Send(HttpMethod.Post, startUrl, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Post, startUrl, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Post, startUrl, null, s.Contributor.Token, ct), HttpStatusCode.OK, ct);

        await AssertError(await Send(HttpMethod.Post, closeUrl, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Post, closeUrl, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Post, closeUrl, null, s.Contributor.Token, ct), HttpStatusCode.OK, ct);
    }

    [Fact]
    public async Task DeleteSprint_ByRole_ContributorsOnlyAndNoOpForOutsiders()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var sprint = await CreateSprint(s.Project.Id, ct);
        var url = $"/sprints/{sprint.Id}";

        // Not visible is not found, and deleting what isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        await AssertStatus(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
        await AssertForbidden(await Send(HttpMethod.Delete, url, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
        await AssertStatus(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), HttpStatusCode.NotFound, ct);
    }

    /// <summary>Creates a planned sprint in the project as the test user (a site admin); it is deleted on dispose.</summary>
    private async Task<GetSprintResponse> CreateSprint(Guid projectId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{projectId}/sprints", new CreateSprintRequest($"Sprint-{Guid.NewGuid()}", today, today.AddDays(13), null), ct);
        response.EnsureSuccessStatusCode();
        var sprint = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", c));
        return sprint;
    }
}
