using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Who can see and manage a project and its work item type opt-ins: every member can read them, only project
/// Admins can change them, and to anyone else the project doesn't exist.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class ProjectsPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task GetProject_ByRole_VisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);

        await AssertError(await Send(HttpMethod.Get, $"/projects/{s.Project.Id}", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        var seen = await ReadAs<GetProjectResponse>(await Send(HttpMethod.Get, $"/projects/{s.Project.Id}", null, s.Viewer.Token, ct), ct);
        Assert.Equal(s.Project.Id, seen.Id);
    }

    [Fact]
    public async Task CreateProject_KeyOfProjectNotVisible_ConflictWithoutExistingProjectId()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var request = new CreateProjectRequest($"Test-Project-{Guid.NewGuid()}", s.Project.Key);

        var outsiderResponse = await Send(HttpMethod.Post, "/projects", request, s.Outsider.Token, ct);
        Assert.Equal(HttpStatusCode.Conflict, outsiderResponse.StatusCode);
        var outsiderError = (await outsiderResponse.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal("ProjectKeyAlreadyExists", outsiderError.ErrorCode);
        Assert.DoesNotContain("ExistingProjectId", outsiderError.Parameters.Keys);

        var viewerResponse = await Send(HttpMethod.Post, "/projects", request, s.Viewer.Token, ct);
        Assert.Equal(HttpStatusCode.Conflict, viewerResponse.StatusCode);
        var viewerError = (await viewerResponse.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(s.Project.Id.ToString(), viewerError.Parameters["ExistingProjectId"]);
    }

    [Fact]
    public async Task ListProjects_NonSiteAdmin_OnlyListsProjectsTheyAreAMemberOf()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var own = await CreateProjectAs(s.Outsider.Token, ct);

        var outsiderList = await ReadAs<GetProjectsResponse>(await Send(HttpMethod.Get, "/projects", null, s.Outsider.Token, ct), ct);
        Assert.Equal([own.Id], outsiderList.Projects.Select(p => p.Id));

        var viewerList = await ReadAs<GetProjectsResponse>(await Send(HttpMethod.Get, "/projects", null, s.Viewer.Token, ct), ct);
        Assert.Equal([s.Project.Id], viewerList.Projects.Select(p => p.Id));
    }

    [Fact]
    public async Task UpdateProject_ByRole_OnlyAdminsCanRename()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/projects/{s.Project.Id}";

        await AssertError(await Send(HttpMethod.Put, url, new UpdateProjectRequest("Renamed"), s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Put, url, new UpdateProjectRequest("Renamed"), s.Viewer.Token, ct), ct);
        await AssertForbidden(await Send(HttpMethod.Put, url, new UpdateProjectRequest("Renamed"), s.Contributor.Token, ct), ct);

        var newName = $"Renamed-{Guid.NewGuid()}";
        var renamed = await ReadAs<GetProjectResponse>(await Send(HttpMethod.Put, url, new UpdateProjectRequest(newName), s.Admin.Token, ct), ct);
        Assert.Equal(newName, renamed.Name);
    }

    [Fact]
    public async Task DeleteProject_ByRole_OnlyAdminsCanDelete()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/projects/{s.Project.Id}";

        // Not visible is not found, and deleting what isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        await AssertForbidden(await Send(HttpMethod.Delete, url, null, s.Viewer.Token, ct), ct);
        await AssertForbidden(await Send(HttpMethod.Delete, url, null, s.Contributor.Token, ct), ct);
        await AssertStatus(await Fixture.Client.GetAsync(url, ct), HttpStatusCode.OK, ct);

        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Admin.Token, ct), HttpStatusCode.NoContent, ct);
        await AssertStatus(await Fixture.Client.GetAsync(url, ct), HttpStatusCode.NotFound, ct);
    }

    [Fact]
    public async Task ProjectWorkItemTypes_ByRole_MembersReadOnlyAdminsChange()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var other = await CreateType($"Type-{Guid.NewGuid()}", null, ct);
        var listUrl = $"/projects/{s.Project.Id}/work-item-types";
        var otherUrl = $"{listUrl}/{other.Id}";

        await AssertError(await Send(HttpMethod.Get, listUrl, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        var types = await ReadAs<GetProjectWorkItemTypesResponse>(await Send(HttpMethod.Get, listUrl, null, s.Viewer.Token, ct), ct);
        Assert.Equal([s.Type.Id], types.WorkItemTypes.Select(t => t.Id));

        await AssertError(await Send(HttpMethod.Put, otherUrl, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Put, otherUrl, null, s.Viewer.Token, ct), ct);
        await AssertForbidden(await Send(HttpMethod.Put, otherUrl, null, s.Contributor.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Put, otherUrl, null, s.Admin.Token, ct), HttpStatusCode.NoContent, ct);
        TrackCleanup(c => Fixture.Client.DeleteAsync(otherUrl, c));

        // Not visible is not found, and opting a project that isn't there out succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, otherUrl, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        var stillOptedIn = await ReadAs<GetProjectWorkItemTypesResponse>(await Send(HttpMethod.Get, listUrl, null, s.Admin.Token, ct), ct);
        Assert.Contains(other.Id, stillOptedIn.WorkItemTypes.Select(t => t.Id));
        await AssertForbidden(await Send(HttpMethod.Delete, otherUrl, null, s.Viewer.Token, ct), ct);
        await AssertForbidden(await Send(HttpMethod.Delete, otherUrl, null, s.Contributor.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Delete, otherUrl, null, s.Admin.Token, ct), HttpStatusCode.NoContent, ct);

        var after = await ReadAs<GetProjectWorkItemTypesResponse>(await Send(HttpMethod.Get, listUrl, null, s.Admin.Token, ct), ct);
        Assert.Equal([s.Type.Id], after.WorkItemTypes.Select(t => t.Id));
    }

    [Fact]
    public async Task ListProjectsForType_NonSiteAdmin_OnlyListsVisibleProjects()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/work-item-types/{s.Type.Id}/projects";

        var outsiderView = await ReadAs<GetWorkItemTypeProjectsResponse>(await Send(HttpMethod.Get, url, null, s.Outsider.Token, ct), ct);
        Assert.Empty(outsiderView.Projects);

        var viewerView = await ReadAs<GetWorkItemTypeProjectsResponse>(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), ct);
        Assert.Equal([s.Project.Id], viewerView.Projects.Select(p => p.Id));
    }
}
