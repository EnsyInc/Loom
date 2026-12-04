using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.RelationshipTypes;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CreateRelationshipTypeTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task CreateRelationshipType_Directional_ReturnsCreatedAndLocationRoundTrips()
    {
        var ct = TestContext.Current.CancellationToken;
        var name = $"blocks-{Guid.NewGuid()}";

        var response = await Fixture.Client.PostAsJsonAsync("/relationship-types", new CreateRelationshipTypeRequest(name, "is blocked by"), ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct);
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/relationship-types/{created!.Id}", c));
        Assert.Equal(name, created!.Name);
        Assert.Equal("is blocked by", created.InverseName);
        Assert.False(created.IsSymmetric);

        Assert.NotNull(response.Headers.Location);
        var getResponse = await Fixture.Client.GetAsync(response.Headers.Location, ct);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    [Fact]
    public async Task CreateRelationshipType_NoInverseName_IsSymmetric()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PostAsJsonAsync("/relationship-types", new CreateRelationshipTypeRequest($"relates-to-{Guid.NewGuid()}", null), ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct);
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/relationship-types/{created!.Id}", c));
        Assert.Null(created!.InverseName);
        Assert.True(created.IsSymmetric);
    }

    [Fact]
    public async Task CreateRelationshipType_EmptyName_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PostAsJsonAsync("/relationship-types", new CreateRelationshipTypeRequest(string.Empty, null), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Name", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateRelationshipType_EmptyInverseName_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PostAsJsonAsync("/relationship-types", new CreateRelationshipTypeRequest($"blocks-{Guid.NewGuid()}", string.Empty), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("InverseName", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateRelationshipType_DuplicateName_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var existing = await CreateRelationshipType($"dup-{Guid.NewGuid()}", null, ct);

        var response = await Fixture.Client.PostAsJsonAsync("/relationship-types", new CreateRelationshipTypeRequest(existing.Name, "inverse"), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeNameAlreadyExists", error!.ErrorCode);
        Assert.Equal(existing.Id.ToString(), error.Parameters["ExistingRelationshipTypeId"]);
    }

    [Fact]
    public async Task CreateRelationshipType_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, "/relationship-types", ct);
    }
}
