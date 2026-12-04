using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.RelationshipTypes;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetRelationshipTypeTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task GetRelationshipType_ExistingId_ReturnsType()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);

        var response = await Fixture.Client.GetAsync($"/relationship-types/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = await response.Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(created.Name, fetched!.Name);
        Assert.Equal("is blocked by", fetched.InverseName);
    }

    [Fact]
    public async Task GetRelationshipType_NonexistentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/relationship-types/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemRelTypeNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetRelationshipType_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/relationship-types/{Guid.NewGuid()}", ct);
    }
}
