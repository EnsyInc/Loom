using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemLinks;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CreateLinkTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task CreateLink_DirectionalType_ReturnsCreatedLabeledFromSource()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{a.Id}/links", new CreateWorkItemLinkRequest(relType.Id, b.Id), ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var link = await response.Content.ReadFromJsonAsync<GetWorkItemLinkResponse>(ApiFixture.JsonOptions, ct);
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/work-items/{a.Id}/links/{link!.Id}", c));
        Assert.Equal(relType.Id, link!.RelationshipTypeId);
        Assert.Equal(relType.Name, link.Label);
        Assert.Equal(b.Id, link.RelatedWorkItemId);
        Assert.True(link.IsOutgoing);
    }

    [Fact]
    public async Task CreateLink_ItemsInDifferentProjects_Succeeds()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(projectA.Id, typeA.Id, "A", ct: ct);
        var b = await CreateWorkItem(projectB.Id, typeB.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);

        var link = await CreateLink(a.Id, relType.Id, b.Id, ct);

        Assert.Equal(b.Id, link.RelatedWorkItemId);
    }

    [Fact]
    public async Task CreateLink_DirectionalType_ReverseDirectionIsADistinctLink()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        await CreateLink(a.Id, relType.Id, b.Id, ct);

        var reverse = await CreateLink(b.Id, relType.Id, a.Id, ct);

        Assert.True(reverse.IsOutgoing);
        Assert.Equal(2, (await GetLinks(a.Id, ct)).Count);
    }

    [Fact]
    public async Task CreateLink_SymmetricType_ReverseDirectionReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);
        var existing = await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{b.Id}/links", new CreateWorkItemLinkRequest(relType.Id, a.Id), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemLinkAlreadyExists", error!.ErrorCode);
        Assert.Equal(existing.Id.ToString(), error.Parameters["ExistingLinkId"]);
    }

    [Fact]
    public async Task CreateLink_SameDirectionTwice_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        var existing = await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{a.Id}/links", new CreateWorkItemLinkRequest(relType.Id, b.Id), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(existing.Id.ToString(), error!.Parameters["ExistingLinkId"]);
    }

    [Fact]
    public async Task CreateLink_ToItself_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{a.Id}/links", new CreateWorkItemLinkRequest(relType.Id, a.Id), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemCannotLinkToItself", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateLink_UnknownSource_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{Guid.NewGuid()}/links", new CreateWorkItemLinkRequest(relType.Id, b.Id), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateLink_UnknownTarget_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{a.Id}/links", new CreateWorkItemLinkRequest(relType.Id, Guid.NewGuid()), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("LinkTargetNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateLink_UnknownRelationshipType_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{a.Id}/links", new CreateWorkItemLinkRequest(Guid.NewGuid(), b.Id), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateLink_MissingIds_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);

        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{a.Id}/links", new CreateWorkItemLinkRequest(Guid.Empty, Guid.Empty), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("RelationshipTypeId", error.Parameters.Keys);
        Assert.Contains("TargetWorkItemId", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateLink_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, $"/work-items/{Guid.NewGuid()}/links", ct);
    }
}
