using System.Net;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteSavedQueryTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task Delete_OwnQuery_Returns204AndIsIdempotent()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct);

        var firstDelete = await Fixture.Client.DeleteAsync($"/saved-queries/{created.Id}", ct);
        var secondDelete = await Fixture.Client.DeleteAsync($"/saved-queries/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, firstDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, secondDelete.StatusCode);
        var get = await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Delete_NonExistent_Returns204()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.DeleteAsync($"/saved-queries/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_AnotherUsersSharedQuery_Returns403AndKeepsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct, other.Token);

        var response = await Fixture.Client.DeleteAsync($"/saved-queries/{created.Id}", ct);

        await AssertError(response, HttpStatusCode.Forbidden, "SavedQueryNotOwner", ct);
        var get = await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    [Fact]
    public async Task Delete_AnotherUsersPrivateQuery_Returns204ButKeepsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct, other.Token);

        var response = await Fixture.Client.DeleteAsync($"/saved-queries/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var ownerGet = await Send(HttpMethod.Get, $"/saved-queries/{created.Id}", null, other.Token, ct);
        Assert.Equal(HttpStatusCode.OK, ownerGet.StatusCode);
    }
}
