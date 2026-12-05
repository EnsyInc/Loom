using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Who can read and change a work item's links: any member of the item's project can list them (minus links to
/// items they can't see), Contributors can add and remove them, and the target of a new link must be visible.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class LinksPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task ListLinks_ByRole_VisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/work-items/{s.Item.Id}/links";

        await AssertError(await Send(HttpMethod.Get, url, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        await AssertStatus(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
    }

    [Fact]
    public async Task CreateAndDeleteLink_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", $"is blocked by-{Guid.NewGuid()}", ct);
        var target = await CreateWorkItem(s.Project.Id, s.Type.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var url = $"/work-items/{s.Item.Id}/links";
        var request = new CreateWorkItemLinkRequest(relType.Id, target.Id);

        await AssertError(await Send(HttpMethod.Post, url, request, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Post, url, request, s.Viewer.Token, ct), ct);
        var link = await CreateLinkAs(s.Contributor.Token, s.Item.Id, request, ct);

        var linkUrl = $"{url}/{link.Id}";
        // Not visible is not found, and deleting what isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, linkUrl, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        Assert.Equal([link.Id], (await GetLinks(s.Item.Id, ct)).Select(l => l.Id));
        await AssertForbidden(await Send(HttpMethod.Delete, linkUrl, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Delete, linkUrl, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
        Assert.Empty(await GetLinks(s.Item.Id, ct));
    }

    [Fact]
    public async Task CreateLink_TargetInProjectNotVisible_LinkTargetNotFoundUntilVisible()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", $"is blocked by-{Guid.NewGuid()}", ct);
        var (otherProject, otherType, _, _) = await CreateReadyProjectAndType(ct);
        var otherItem = await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var request = new CreateWorkItemLinkRequest(relType.Id, otherItem.Id);

        await AssertError(await Send(HttpMethod.Post, $"/work-items/{s.Item.Id}/links", request, s.Contributor.Token, ct), HttpStatusCode.NotFound, "LinkTargetNotFound", ct);

        // Seeing the target's project is enough; changing it isn't needed.
        await AddMember(otherProject.Id, s.Contributor.Id, ProjectRole.Viewer, ct);
        var link = await CreateLinkAs(s.Contributor.Token, s.Item.Id, request, ct);
        Assert.Equal(otherItem.Id, link.RelatedWorkItemId);
    }

    [Fact]
    public async Task ListLinks_OtherItemInProjectNotVisible_LinkOmitted()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", $"is blocked by-{Guid.NewGuid()}", ct);
        var sameProjectItem = await CreateWorkItem(s.Project.Id, s.Type.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var (otherProject, otherType, _, _) = await CreateReadyProjectAndType(ct);
        var otherItem = await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var visibleLink = await CreateLink(s.Item.Id, relType.Id, sameProjectItem.Id, ct);
        var hiddenLink = await CreateLink(s.Item.Id, relType.Id, otherItem.Id, ct);
        var url = $"/work-items/{s.Item.Id}/links";

        var viewerLinks = await ReadAs<GetWorkItemLinksResponse>(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), ct);
        Assert.Equal([visibleLink.Id], viewerLinks.Links.Select(l => l.Id));
        Assert.Equal([visibleLink.Id, hiddenLink.Id], (await GetLinks(s.Item.Id, ct)).Select(l => l.Id));

        await AddMember(otherProject.Id, s.Viewer.Id, ProjectRole.Viewer, ct);
        var afterJoining = await ReadAs<GetWorkItemLinksResponse>(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), ct);
        Assert.Equal([visibleLink.Id, hiddenLink.Id], afterJoining.Links.Select(l => l.Id));
    }

    [Fact]
    public async Task DeleteLink_OtherItemInProjectNotVisible_LeavesLinkInPlace()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", $"is blocked by-{Guid.NewGuid()}", ct);
        var (otherProject, otherType, _, _) = await CreateReadyProjectAndType(ct);
        var otherItem = await CreateWorkItem(otherProject.Id, otherType.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var hiddenLink = await CreateLink(s.Item.Id, relType.Id, otherItem.Id, ct);
        var linkUrl = $"/work-items/{s.Item.Id}/links/{hiddenLink.Id}";

        // Not visible is not found, and deleting what isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, linkUrl, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
        Assert.Equal([hiddenLink.Id], (await GetLinks(s.Item.Id, ct)).Select(l => l.Id));

        await AddMember(otherProject.Id, s.Contributor.Id, ProjectRole.Viewer, ct);
        await AssertStatus(await Send(HttpMethod.Delete, linkUrl, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
        Assert.Empty(await GetLinks(s.Item.Id, ct));
    }

    /// <summary>Creates a link as the user <paramref name="token"/> belongs to; it is removed on dispose by the test user.</summary>
    private async Task<GetWorkItemLinkResponse> CreateLinkAs(string token, Guid workItemId, CreateWorkItemLinkRequest request, CancellationToken ct)
    {
        var response = await Send(HttpMethod.Post, $"/work-items/{workItemId}/links", request, token, ct);
        await AssertStatus(response, HttpStatusCode.Created, ct);
        var link = (await response.Content.ReadFromJsonAsync<GetWorkItemLinkResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/work-items/{workItemId}/links/{link.Id}", c));
        return link;
    }
}
