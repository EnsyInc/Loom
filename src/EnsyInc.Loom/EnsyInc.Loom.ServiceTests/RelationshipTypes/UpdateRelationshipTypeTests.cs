using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.RelationshipTypes;

[Collection(ApiCollectionDefinition.Name)]
public sealed class UpdateRelationshipTypeTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task UpdateRelationshipType_Rename_ReflectsInSubsequentGet()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateRelationshipType($"before-{Guid.NewGuid()}", "before inverse", ct);
        var newName = $"after-{Guid.NewGuid()}";

        var response = await Fixture.Client.PutAsJsonAsync($"/relationship-types/{created.Id}", new UpdateRelationshipTypeRequest(newName, "after inverse"), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await (await Fixture.Client.GetAsync($"/relationship-types/{created.Id}", ct))
            .Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(newName, fetched!.Name);
        Assert.Equal("after inverse", fetched.InverseName);
    }

    [Fact]
    public async Task UpdateRelationshipType_RenameWhileInUse_RelabelsExistingLinks()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);
        await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/relationship-types/{relType.Id}", new UpdateRelationshipTypeRequest(relType.Name, "is held up by"), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("is held up by", Assert.Single(await GetLinks(b.Id, ct)).Label);
    }

    [Fact]
    public async Task UpdateRelationshipType_SwitchSymmetryWhileInUse_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);
        await CreateLink(a.Id, relType.Id, b.Id, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/relationship-types/{relType.Id}", new UpdateRelationshipTypeRequest(relType.Name, "now directional"), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeSymmetryLocked", error!.ErrorCode);
    }

    [Fact]
    public async Task UpdateRelationshipType_SwitchSymmetryWhileUnused_Succeeds()
    {
        var ct = TestContext.Current.CancellationToken;
        var relType = await CreateRelationshipType($"relates-{Guid.NewGuid()}", null, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/relationship-types/{relType.Id}", new UpdateRelationshipTypeRequest(relType.Name, "now directional"), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct);
        Assert.False(updated!.IsSymmetric);
    }

    [Fact]
    public async Task UpdateRelationshipType_NameTakenByAnother_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateRelationshipType($"taken-{Guid.NewGuid()}", null, ct);
        var relType = await CreateRelationshipType($"mine-{Guid.NewGuid()}", null, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/relationship-types/{relType.Id}", new UpdateRelationshipTypeRequest(other.Name, null), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeNameAlreadyExists", error!.ErrorCode);
    }

    [Fact]
    public async Task UpdateRelationshipType_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PutAsJsonAsync($"/relationship-types/{Guid.NewGuid()}", new UpdateRelationshipTypeRequest("Ghost", null), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task UpdateRelationshipType_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/relationship-types/{Guid.NewGuid()}", ct);
    }
}
