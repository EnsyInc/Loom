using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemLinks;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetLinksTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task GetLinks_DirectionalLink_TargetSideSeesInverseLabel()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        var created = await CreateLink(a.Id, relType.Id, b.Id, ct);

        var fromTarget = Assert.Single(await GetLinks(b.Id, ct));

        Assert.Equal(created.Id, fromTarget.Id);
        Assert.Equal("is blocked by", fromTarget.Label);
        Assert.Equal(a.Id, fromTarget.RelatedWorkItemId);
        Assert.False(fromTarget.IsOutgoing);
    }

    [Fact]
    public async Task GetLinks_SymmetricLink_BothSidesSeeSameLabel()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);
        await CreateLink(a.Id, relType.Id, b.Id, ct);

        var fromA = Assert.Single(await GetLinks(a.Id, ct));
        var fromB = Assert.Single(await GetLinks(b.Id, ct));

        Assert.Equal(relType.Name, fromA.Label);
        Assert.Equal(relType.Name, fromB.Label);
        Assert.Equal(b.Id, fromA.RelatedWorkItemId);
        Assert.Equal(a.Id, fromB.RelatedWorkItemId);
    }

    [Fact]
    public async Task GetLinks_ItemWithNoLinks_ReturnsEmpty()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);

        Assert.Empty(await GetLinks(a.Id, ct));
    }

    [Fact]
    public async Task GetLinks_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/work-items/{Guid.NewGuid()}/links", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetLinks_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/work-items/{Guid.NewGuid()}/links", ct);
    }
}
