using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Queries only match items of projects the caller can see: <c>POST /work-items/query</c>, and a saved query's
/// results, which run with the visibility of whoever asks for them (so a shared query can give different users
/// different results). Tying a saved query to a project needs the caller to see that project.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class QueriesPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task Query_NonSiteAdmin_OnlyMatchesItemsOfVisibleProjectsAndCountsOnlyThose()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var second = await CreateWorkItem(s.Project.Id, s.Type.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var (otherProject, otherType, _, _) = await CreateReadyProjectAndType(ct);
        await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var both = new WorkItemFilterRequest(ProjectIds: [s.Project.Id, otherProject.Id]);

        var asViewer = await QueryAs(s.Viewer.Token, new WorkItemFilterRequest(), ct);
        Assert.Equal(2, asViewer.Total);
        Assert.Equal(new[] { s.Item.Id, second.Id }.Order(), asViewer.Items.Select(i => i.Id).Order());

        var page = await QueryAs(s.Viewer.Token, both, ct, limit: 1);
        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
        Assert.Contains(page.Items.Single().Id, new[] { s.Item.Id, second.Id });

        var hidden = await QueryAs(s.Viewer.Token, new WorkItemFilterRequest(ProjectIds: [otherProject.Id]), ct);
        Assert.Equal(0, hidden.Total);
        Assert.Empty(hidden.Items);

        var asOutsider = await QueryAs(s.Outsider.Token, both, ct);
        Assert.Equal(0, asOutsider.Total);
        Assert.Empty(asOutsider.Items);

        var asSiteAdmin = await QueryAs(null, both, ct);
        Assert.Equal(4, asSiteAdmin.Total);
    }

    [Fact]
    public async Task SavedQueryResults_SharedQuery_DifferPerCallersVisibility()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var (otherProject, otherType, _, _) = await CreateReadyProjectAndType(ct);
        var otherItem = await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        await AddMember(otherProject.Id, s.Contributor.Id, ProjectRole.Viewer, ct);
        var saved = await SaveQuery(null, new SaveQueryRequest($"Query-{Guid.NewGuid()}", null, IsShared: true, new WorkItemFilterRequest(ProjectIds: [s.Project.Id, otherProject.Id])), ct);

        var asViewer = await ResultsAs(s.Viewer.Token, saved.Id, ct);
        Assert.Equal(1, asViewer.Total);
        Assert.Equal([s.Item.Id], asViewer.Items.Select(i => i.Id));

        var asContributor = await ResultsAs(s.Contributor.Token, saved.Id, ct);
        Assert.Equal(2, asContributor.Total);
        Assert.Equal(new[] { s.Item.Id, otherItem.Id }.Order(), asContributor.Items.Select(i => i.Id).Order());

        var asOutsider = await ResultsAs(s.Outsider.Token, saved.Id, ct);
        Assert.Equal(0, asOutsider.Total);
        Assert.Empty(asOutsider.Items);

        var asOwner = await ResultsAs(null, saved.Id, ct);
        Assert.Equal(2, asOwner.Total);
    }

    [Fact]
    public async Task SaveQuery_WithProjectNotVisible_ProjectNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var (otherProject, _, _, _) = await CreateReadyProjectAndType(ct);
        var forProject = new SaveQueryRequest($"Query-{Guid.NewGuid()}", s.Project.Id, IsShared: false, null);

        await AssertError(await Send(HttpMethod.Post, "/saved-queries", forProject, s.Outsider.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        var saved = await SaveQuery(s.Viewer.Token, forProject, ct);
        Assert.Equal(s.Project.Id, saved.ProjectId);

        var moved = forProject with { ProjectId = otherProject.Id };
        await AssertError(await Send(HttpMethod.Put, $"/saved-queries/{saved.Id}", moved, s.Viewer.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);

        await AddMember(otherProject.Id, s.Viewer.Id, ProjectRole.Viewer, ct);
        var updated = await ReadAs<GetSavedQueryResponse>(await Send(HttpMethod.Put, $"/saved-queries/{saved.Id}", moved, s.Viewer.Token, ct), ct);
        Assert.Equal(otherProject.Id, updated.ProjectId);
    }

    [Fact]
    public async Task SharedSavedQuery_TiedToProjectNotVisible_HiddenFromOthers()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var saved = await SaveQuery(s.Viewer.Token, new SaveQueryRequest($"Query-{Guid.NewGuid()}", s.Project.Id, IsShared: true, null), ct);

        var outsiderList = await ReadAs<GetSavedQueriesResponse>(await Send(HttpMethod.Get, "/saved-queries", null, s.Outsider.Token, ct), ct);
        Assert.DoesNotContain(saved.Id, outsiderList.SavedQueries.Select(q => q.Id));
        await AssertError(await Send(HttpMethod.Get, $"/saved-queries/{saved.Id}", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
        await AssertError(await Send(HttpMethod.Get, $"/saved-queries/{saved.Id}/results", null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "SavedQueryNotFound", ct);

        var contributorList = await ReadAs<GetSavedQueriesResponse>(await Send(HttpMethod.Get, "/saved-queries", null, s.Contributor.Token, ct), ct);
        Assert.Contains(saved.Id, contributorList.SavedQueries.Select(q => q.Id));
        await AssertStatus(await Send(HttpMethod.Get, $"/saved-queries/{saved.Id}", null, s.Contributor.Token, ct), HttpStatusCode.OK, ct);

        // The owner keeps seeing their own query, even after leaving the project.
        await AssertStatus(await Send(HttpMethod.Delete, $"/projects/{s.Project.Id}/members/{s.Viewer.Id}", null, s.Viewer.Token, ct), HttpStatusCode.NoContent, ct);
        var ownerList = await ReadAs<GetSavedQueriesResponse>(await Send(HttpMethod.Get, "/saved-queries", null, s.Viewer.Token, ct), ct);
        Assert.Contains(saved.Id, ownerList.SavedQueries.Select(q => q.Id));
        await AssertStatus(await Send(HttpMethod.Get, $"/saved-queries/{saved.Id}", null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
    }

    private async Task<QueryWorkItemsResponse> QueryAs(string? token, WorkItemFilterRequest filter, CancellationToken ct, int? limit = null)
    {
        var url = limit is null ? "/work-items/query" : $"/work-items/query?limit={limit}";
        return await ReadAs<QueryWorkItemsResponse>(await Send(HttpMethod.Post, url, new QueryWorkItemsRequest(filter), token, ct), ct);
    }

    private async Task<QueryWorkItemsResponse> ResultsAs(string? token, Guid savedQueryId, CancellationToken ct)
        => await ReadAs<QueryWorkItemsResponse>(await Send(HttpMethod.Get, $"/saved-queries/{savedQueryId}/results", null, token, ct), ct);

    /// <summary>Saves a query, which must succeed, as the user <paramref name="token"/> belongs to (default: the test user); its owner deletes it on dispose.</summary>
    private async Task<GetSavedQueryResponse> SaveQuery(string? token, SaveQueryRequest request, CancellationToken ct)
    {
        var response = await Send(HttpMethod.Post, "/saved-queries", request, token, ct);
        await AssertStatus(response, HttpStatusCode.Created, ct);
        var saved = (await response.Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Send(HttpMethod.Delete, $"/saved-queries/{saved.Id}", null, token, c));
        return saved;
    }
}
