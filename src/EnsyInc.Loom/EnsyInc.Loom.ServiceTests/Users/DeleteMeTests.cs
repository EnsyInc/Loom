using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.SavedQueries;

namespace EnsyInc.Loom.ServiceTests.Users;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteMeTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteMe_Returns204AndNextSignInProvisionsNewUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = MintUserToken();
        var original = await GetMe(token, ct);

        var response = await Send(HttpMethod.Delete, "/users/me", null, token, ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var reprovisioned = await GetMe(token, ct);
        Assert.NotEqual(original.Id, reprovisioned.Id);
    }

    [Fact]
    public async Task DeleteMe_DeletesTheirSavedQueries()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = MintUserToken();
        var shared = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct, token);
        var priv = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct, token);

        (await Send(HttpMethod.Delete, "/users/me", null, token, ct)).EnsureSuccessStatusCode();

        // Others no longer see the shared one, by id or in their list.
        await AssertError(await Fixture.Client.GetAsync($"/saved-queries/{shared.Id}", ct), HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
        var listResponse = await Fixture.Client.GetAsync("/saved-queries", ct);
        listResponse.EnsureSuccessStatusCode();
        var list = (await listResponse.Content.ReadFromJsonAsync<GetSavedQueriesResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.DoesNotContain(list.SavedQueries, q => q.Id == shared.Id);

        // Signing in again is a new account, which doesn't get either query back.
        await AssertError(await Send(HttpMethod.Get, $"/saved-queries/{shared.Id}", null, token, ct), HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
        await AssertError(await Send(HttpMethod.Get, $"/saved-queries/{priv.Id}", null, token, ct), HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task DeleteMe_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, "/users/me", ct);
    }

    /// <summary>Mints a token for a brand-new identity; whichever user it resolves to last is deleted on dispose.</summary>
    private string MintUserToken()
    {
        var token = Fixture.MockEntraIssuer.MintToken($"servicetests-{Guid.NewGuid()}", "Deleted", "User", $"{Guid.NewGuid()}@example.com");
        TrackUserCleanup(token);
        return token;
    }

    private async Task<GetUserResponse> GetMe(string token, CancellationToken ct)
    {
        var response = await Send(HttpMethod.Get, "/users/me", null, token, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!;
    }
}
