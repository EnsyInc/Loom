using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.SavedQueries;

namespace EnsyInc.Loom.ServiceTests.Users;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetUsersTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task GetUsers_MatchesNameOrEmailOrderedByName()
    {
        var ct = TestContext.Current.CancellationToken;
        var marker = Guid.NewGuid().ToString("N");
        var byLastName = await ProvisionUser("Beta", $"Last-{marker}", $"{Guid.NewGuid()}@example.com", ct);
        var byFirstName = await ProvisionUser($"Alpha-{marker}", "Last", $"{Guid.NewGuid()}@example.com", ct);
        var byEmail = await ProvisionUser("Gamma", "Last", $"{marker}@example.com", ct);
        await ProvisionUser("Delta", "Unrelated", $"{Guid.NewGuid()}@example.com", ct);

        // Any signed-in user can search, not only site admins; matching is case-insensitive.
        var nonAdmin = await CreateOtherUser(ct);
        var users = await GetUsers(marker.ToUpperInvariant(), nonAdmin.Token, ct);

        Assert.Equal([byFirstName, byLastName, byEmail], users.Select(u => u.Id));
        var first = users[0];
        Assert.Equal($"Alpha-{marker}", first.FirstName);
        Assert.Equal("Last", first.LastName);
    }

    [Fact]
    public async Task GetUsers_DeletedUser_NotListed()
    {
        var ct = TestContext.Current.CancellationToken;
        var marker = Guid.NewGuid().ToString("N");
        var token = MintUserToken("Deleted", marker);
        await GetMeId(token, ct);

        (await Send(HttpMethod.Delete, "/users/me", null, token, ct)).EnsureSuccessStatusCode();

        Assert.Empty(await GetUsers(marker, null, ct));
    }

    [Fact]
    public async Task GetUsers_NoMatches_ReturnsEmpty()
    {
        var ct = TestContext.Current.CancellationToken;

        Assert.Empty(await GetUsers(Guid.NewGuid().ToString("N"), null, ct));
    }

    [Fact]
    public async Task GetUsers_NoSearch_ReturnsUsers()
    {
        var ct = TestContext.Current.CancellationToken;

        // At least the default test user exists; the list is capped at 50.
        var users = await GetUsers(null, null, ct);

        Assert.InRange(users.Count, 1, 50);
    }

    [Fact]
    public async Task GetUsers_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, "/users", ct);
    }

    private string MintUserToken(string firstName, string lastName, string? email = null)
    {
        var token = Fixture.MockEntraIssuer.MintToken($"servicetests-{Guid.NewGuid()}", firstName, lastName, email ?? $"{Guid.NewGuid()}@example.com");
        TrackUserCleanup(token);
        return token;
    }

    private async Task<Guid> ProvisionUser(string firstName, string lastName, string email, CancellationToken ct)
        => await GetMeId(MintUserToken(firstName, lastName, email), ct);

    private async Task<Guid> GetMeId(string token, CancellationToken ct)
    {
        var response = await Send(HttpMethod.Get, "/users/me", null, token, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!.Id;
    }

    private async Task<IReadOnlyList<UserSummaryResponse>> GetUsers(string? search, string? token, CancellationToken ct)
    {
        var url = search is null ? "/users" : $"/users?search={Uri.EscapeDataString(search)}";
        var response = await Send(HttpMethod.Get, url, null, token, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.Content.ReadFromJsonAsync<GetUsersResponse>(ApiFixture.JsonOptions, ct))!.Users];
    }
}
