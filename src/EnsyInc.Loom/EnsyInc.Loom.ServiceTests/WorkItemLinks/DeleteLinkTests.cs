using System.Net;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemLinks;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteLinkTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteLink_FromTargetSide_RemovesItForBothItems()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        var link = await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{b.Id}/links/{link.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await GetLinks(a.Id, ct));
        Assert.Empty(await GetLinks(b.Id, ct));
    }

    [Fact]
    public async Task DeleteLink_CalledTwice_BothReturnNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);
        var link = await CreateLink(a.Id, relType.Id, b.Id, ct);

        var first = await Fixture.Client.DeleteAsync($"/work-items/{a.Id}/links/{link.Id}", ct);
        var second = await Fixture.Client.DeleteAsync($"/work-items/{a.Id}/links/{link.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task DeleteLink_ThroughUnrelatedItem_LeavesLinkInPlace()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var c = await CreateWorkItem(project.Id, type.Id, "C", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);
        var link = await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{c.Id}/links/{link.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Single(await GetLinks(a.Id, ct));
    }

    [Fact]
    public async Task DeleteLink_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/work-items/{Guid.NewGuid()}/links/{Guid.NewGuid()}", ct);
    }
}
