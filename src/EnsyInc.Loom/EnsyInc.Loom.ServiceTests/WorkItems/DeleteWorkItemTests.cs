using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteWorkItemTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteWorkItem_ExistingItem_ReturnsNoContentAndIsGone()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{created.Id}", ct);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getResponse = await Fixture.Client.GetAsync($"/work-items/{created.Id}", ct);
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteWorkItem_AlreadyDeleted_StillReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await Fixture.Client.DeleteAsync($"/work-items/{created.Id}", ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteWorkItem_UnknownId_StillReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.DeleteAsync($"/work-items/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteWorkItem_HasChildren_OrphansThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var child = await CreateWorkItem(project.Id, type.Id, "Child", parentId: parent.Id, ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{parent.Id}", ct);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var getChild = await Fixture.Client.GetAsync($"/work-items/{child.Id}", ct);
        Assert.Equal(HttpStatusCode.OK, getChild.StatusCode);
        var childNow = await getChild.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct);
        Assert.Null(childNow!.ParentId);
    }

    [Fact]
    public async Task DeleteWorkItem_HasLinks_RemovesThemFromTheOtherItems()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var deleted = await CreateWorkItem(project.Id, type.Id, "Deleted", ct: ct);
        var blocker = await CreateWorkItem(project.Id, type.Id, "Blocker", ct: ct);
        var related = await CreateWorkItem(project.Id, type.Id, "Related", ct: ct);
        var blocks = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        var relates = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);
        await CreateLink(blocker.Id, blocks.Id, deleted.Id, ct);
        await CreateLink(deleted.Id, relates.Id, related.Id, ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{deleted.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await GetLinks(blocker.Id, ct));
        Assert.Empty(await GetLinks(related.Id, ct));
    }

    [Fact]
    public async Task DeleteWorkItem_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/work-items/{Guid.NewGuid()}", ct);
    }
}
