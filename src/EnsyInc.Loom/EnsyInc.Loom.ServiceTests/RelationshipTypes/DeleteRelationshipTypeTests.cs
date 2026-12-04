using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.RelationshipTypes;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteRelationshipTypeTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteRelationshipType_CalledTwice_BothReturnNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var relType = await CreateRelationshipType($"delete-me-{Guid.NewGuid()}", null, ct);

        var first = await Fixture.Client.DeleteAsync($"/relationship-types/{relType.Id}", ct);
        var second = await Fixture.Client.DeleteAsync($"/relationship-types/{relType.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [Fact]
    public async Task DeleteRelationshipType_UsedByLink_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.DeleteAsync($"/relationship-types/{relType.Id}", ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeInUse", error!.ErrorCode);
    }

    [Fact]
    public async Task DeleteRelationshipType_AfterLinkedItemDeleted_ReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        await CreateLink(a.Id, relType.Id, b.Id, ct);

        // Deleting either end removes the link, so it can't keep the type blocked.
        var deleteItemResponse = await Fixture.Client.DeleteAsync($"/work-items/{b.Id}", ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteItemResponse.StatusCode);

        var response = await Fixture.Client.DeleteAsync($"/relationship-types/{relType.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteRelationshipType_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/relationship-types/{Guid.NewGuid()}", ct);
    }
}
