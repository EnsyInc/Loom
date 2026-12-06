using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Who can see and change work items: any member of the item's project can read it, Contributors and Admins can
/// change it, and to anyone else it doesn't exist. Lists only include items of visible projects.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class WorkItemsPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task GetWorkItem_ByRole_VisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);

        await AssertError(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        var seen = await ReadAs<GetWorkItemResponse>(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}", null, s.Viewer.Token, ct), ct);
        Assert.Equal(s.Item.Id, seen.Id);
    }

    [Fact]
    public async Task ListWorkItems_NonSiteAdmin_OnlyListsItemsOfVisibleProjects()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);

        var outsiderAll = await ReadAs<GetWorkItemsResponse>(await Send(HttpMethod.Get, "/work-items", null, s.Outsider.Token, ct), ct);
        Assert.Empty(outsiderAll.WorkItems);
        var outsiderFiltered = await ReadAs<GetWorkItemsResponse>(await Send(HttpMethod.Get, $"/work-items?projectId={s.Project.Id}", null, s.Outsider.Token, ct), ct);
        Assert.Empty(outsiderFiltered.WorkItems);

        var viewerAll = await ReadAs<GetWorkItemsResponse>(await Send(HttpMethod.Get, "/work-items", null, s.Viewer.Token, ct), ct);
        Assert.Equal([s.Item.Id], viewerAll.WorkItems.Select(i => i.Id));
    }

    [Fact]
    public async Task CreateWorkItem_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var request = new CreateWorkItemRequest(s.Project.Id, s.Type.Id, $"Item-{Guid.NewGuid()}", null, null, null, null, null);

        await AssertError(await Send(HttpMethod.Post, "/work-items", request, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Post, "/work-items", request, s.Viewer.Token, ct), ct);

        var created = await CreateWorkItemAs(s.Contributor.Token, s.Project.Id, s.Type.Id, ct);
        Assert.Equal(s.Project.Id, created.ProjectId);
    }

    [Fact]
    public async Task UpdateWorkItem_ByRole_ContributorsOnly()
        => await AssertContributorOnly(s => (HttpMethod.Put, $"/work-items/{s.Item.Id}", new UpdateWorkItemRequest("Renamed", null, null, null)), HttpStatusCode.OK);

    [Fact]
    public async Task TransitionStatus_ByRole_ContributorsOnly()
        => await AssertContributorOnly(s => (HttpMethod.Put, $"/work-items/{s.Item.Id}/status", new TransitionWorkItemStatusRequest(s.InProgress.Id)), HttpStatusCode.OK);

    [Fact]
    public async Task SetParent_ByRole_ContributorsOnly()
        => await AssertContributorOnly(s => (HttpMethod.Put, $"/work-items/{s.Item.Id}/parent", new SetWorkItemParentRequest(null)), HttpStatusCode.OK);

    [Fact]
    public async Task SetSprint_ByRole_ContributorsOnly()
        => await AssertContributorOnly(s => (HttpMethod.Put, $"/work-items/{s.Item.Id}/sprint", new SetWorkItemSprintRequest(null)), HttpStatusCode.OK);

    [Fact]
    public async Task DeleteWorkItem_ByRole_ContributorsOnlyAndNoOpForOutsiders()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/work-items/{s.Item.Id}";

        // Not visible is not found, and deleting what isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        await AssertStatus(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
        await AssertForbidden(await Send(HttpMethod.Delete, url, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
        await AssertStatus(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), HttpStatusCode.NotFound, ct);
    }

    [Fact]
    public async Task SetParent_ParentInAnotherProject_NotFoundUnlessVisible()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var (otherProject, otherType, _, _) = await CreateReadyProjectAndType(ct);
        var otherItem = await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var url = $"/work-items/{s.Item.Id}/parent";

        await AssertError(await Send(HttpMethod.Put, url, new SetWorkItemParentRequest(otherItem.Id), s.Contributor.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        var create = new CreateWorkItemRequest(s.Project.Id, s.Type.Id, $"Item-{Guid.NewGuid()}", null, null, otherItem.Id, null, null);
        await AssertError(await Send(HttpMethod.Post, "/work-items", create, s.Contributor.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);

        await AddMember(otherProject.Id, s.Contributor.Id, ProjectRole.Viewer, ct);
        await AssertError(await Send(HttpMethod.Put, url, new SetWorkItemParentRequest(otherItem.Id), s.Contributor.Token, ct), HttpStatusCode.BadRequest, "ParentMustBeInSameProject", ct);
        await AssertError(await Send(HttpMethod.Post, "/work-items", create, s.Contributor.Token, ct), HttpStatusCode.BadRequest, "ParentMustBeInSameProject", ct);
    }

    [Fact]
    public async Task SetSprint_SprintInAnotherProject_NotFoundUnlessVisible()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var otherProject = await CreateProject($"Project-{Guid.NewGuid()}", ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sprintResponse = await Fixture.Client.PostAsJsonAsync($"/projects/{otherProject.Id}/sprints", new CreateSprintRequest($"Sprint-{Guid.NewGuid()}", today, today.AddDays(13), null), ct);
        sprintResponse.EnsureSuccessStatusCode();
        var sprint = (await sprintResponse.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/sprints/{sprint.Id}", c));
        var url = $"/work-items/{s.Item.Id}/sprint";

        await AssertError(await Send(HttpMethod.Put, url, new SetWorkItemSprintRequest(sprint.Id), s.Contributor.Token, ct), HttpStatusCode.NotFound, "SprintNotFound", ct);

        await AddMember(otherProject.Id, s.Contributor.Id, ProjectRole.Viewer, ct);
        await AssertError(await Send(HttpMethod.Put, url, new SetWorkItemSprintRequest(sprint.Id), s.Contributor.Token, ct), HttpStatusCode.BadRequest, "SprintNotInProject", ct);
    }

    /// <summary>
    /// The request built from a scenario is a 404 (WorkItemNotFound) for an outsider and a 403 for a Viewer, and
    /// succeeds with <paramref name="success"/> for a Contributor.
    /// </summary>
    private async Task AssertContributorOnly(Func<Scenario, (HttpMethod Method, string Url, object? Body)> build, HttpStatusCode success)
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var (method, url, body) = build(s);

        await AssertError(await Send(method, url, body, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        await AssertForbidden(await Send(method, url, body, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(method, url, body, s.Contributor.Token, ct), success, ct);
    }
}
