using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.RelationshipTypes;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetRelationshipTypesTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task GetRelationshipTypes_IncludesCreatedType()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);

        var response = await Fixture.Client.GetAsync("/relationship-types", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GetRelationshipTypesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Contains(body!.RelationshipTypes, t => t.Id == created.Id);
    }

    [Fact]
    public async Task GetRelationshipTypes_ExcludesDeletedType()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateRelationshipType($"gone-{Guid.NewGuid()}", null, ct);
        await Fixture.Client.DeleteAsync($"/relationship-types/{created.Id}", ct);

        var response = await Fixture.Client.GetAsync("/relationship-types", ct);

        var body = await response.Content.ReadFromJsonAsync<GetRelationshipTypesResponse>(ApiFixture.JsonOptions, ct);
        Assert.DoesNotContain(body!.RelationshipTypes, t => t.Id == created.Id);
    }

    [Fact]
    public async Task GetRelationshipTypes_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, "/relationship-types", ct);
    }
}
