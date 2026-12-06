using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.SavedQueries;

namespace EnsyInc.Loom.ServiceTests.Users;

/// <summary><c>DELETE /users/{id}</c>, as the default test user (a site admin) unless a test says otherwise.</summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteUserTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteUser_SiteAdmin_Returns204AndNextSignInProvisionsNewUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var target = await CreateOtherUser(ct);

        var response = await Fixture.Client.DeleteAsync($"/users/{target.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.NotEqual(target.Id, await GetMeId(target.Token, ct));
    }

    [Fact]
    public async Task DeleteUser_DeletesTheirSavedQueries()
    {
        var ct = TestContext.Current.CancellationToken;
        var target = await CreateOtherUser(ct);
        var shared = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct, target.Token);

        (await Fixture.Client.DeleteAsync($"/users/{target.Id}", ct)).EnsureSuccessStatusCode();

        await AssertError(await Fixture.Client.GetAsync($"/saved-queries/{shared.Id}", ct), HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
        var listResponse = await Fixture.Client.GetAsync("/saved-queries", ct);
        listResponse.EnsureSuccessStatusCode();
        var list = (await listResponse.Content.ReadFromJsonAsync<GetSavedQueriesResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.DoesNotContain(list.SavedQueries, q => q.Id == shared.Id);
    }

    [Fact]
    public async Task DeleteUser_AlreadyDeletedOrUnknown_Returns204()
    {
        var ct = TestContext.Current.CancellationToken;
        var target = await CreateOtherUser(ct);
        (await Fixture.Client.DeleteAsync($"/users/{target.Id}", ct)).EnsureSuccessStatusCode();

        var again = await Fixture.Client.DeleteAsync($"/users/{target.Id}", ct);
        var unknown = await Fixture.Client.DeleteAsync($"/users/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
    }

    [Fact]
    public async Task DeleteUser_NonAdmin_Returns403AndUserIsKept()
    {
        var ct = TestContext.Current.CancellationToken;
        var nonAdmin = await CreateOtherUser(ct);
        var target = await CreateOtherUser(ct);

        var response = await Send(HttpMethod.Delete, $"/users/{target.Id}", null, nonAdmin.Token, ct);

        await AssertError(response, HttpStatusCode.Forbidden, "Forbidden", ct);
        Assert.Equal(target.Id, await GetMeId(target.Token, ct));
    }

    [Fact]
    public async Task DeleteUser_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/users/{Guid.NewGuid()}", ct);
    }

    private async Task<Guid> GetMeId(string token, CancellationToken ct)
    {
        var response = await Send(HttpMethod.Get, "/users/me", null, token, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!.Id;
    }
}
