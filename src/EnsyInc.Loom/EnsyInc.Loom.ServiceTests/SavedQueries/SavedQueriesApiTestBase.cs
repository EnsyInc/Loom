using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItemQueries;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

/// <summary>
/// Shared setup for saved query tests: saving queries (as the default test user or as another user),
/// and sending requests as another user. Builds on <see cref="WorkItemQueriesApiTestBase"/> for the
/// projects, items and fields the queries match on.
/// </summary>
public abstract class SavedQueriesApiTestBase(ApiFixture fixture) : WorkItemQueriesApiTestBase(fixture)
{
    /// <summary>A second signed-in user: their id, and a bearer token to send requests as them.</summary>
    protected sealed record OtherUser(Guid Id, string Token);

    /// <summary>Provisions a second, distinct user and returns their id and token.</summary>
    protected async Task<OtherUser> CreateOtherUser(CancellationToken ct)
    {
        var token = Fixture.MockEntraIssuer.MintToken($"servicetests-{Guid.NewGuid()}", "Other", "User", $"{Guid.NewGuid()}@example.com");
        TrackUserCleanup(token);
        var response = await Send(HttpMethod.Get, "/users/me", null, token, ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!;
        return new OtherUser(body.Id, token);
    }

    /// <summary>Sends a request, as the user <paramref name="token"/> belongs to, or as the default test user when null.</summary>
    protected async Task<HttpResponseMessage> Send(HttpMethod method, string url, object? body, string? token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: ApiFixture.JsonOptions);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await Fixture.Client.SendAsync(request, ct);
    }

    /// <summary>Posts the request as-is. If it creates a query, its deletion (by its owner) is tracked.</summary>
    protected async Task<HttpResponseMessage> PostSavedQuery(SaveQueryRequest request, CancellationToken ct, string? token = null)
    {
        var response = await Send(HttpMethod.Post, "/saved-queries", request, token, ct);
        if (response.StatusCode == HttpStatusCode.Created)
        {
            // Taken from the Location header, so the body is left unread for the caller.
            TrackSavedQueryCleanup(Guid.Parse(response.Headers.Location!.Segments[^1]), token);
        }

        return response;
    }

    /// <summary>Saves a query, which must succeed, as the user <paramref name="token"/> belongs to (default: the test user).</summary>
    protected async Task<GetSavedQueryResponse> CreateSavedQuery(SaveQueryRequest request, CancellationToken ct, string? token = null)
    {
        var response = await PostSavedQuery(request, ct, token);
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        return (await response.Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
    }

    protected void TrackSavedQueryCleanup(Guid savedQueryId, string? ownerToken)
        => TrackCleanup(c => Send(HttpMethod.Delete, $"/saved-queries/{savedQueryId}", null, ownerToken, c));

    protected Task<HttpResponseMessage> GetResults(Guid savedQueryId, CancellationToken ct, string? token = null, int? offset = null, int? limit = null)
    {
        var parameters = new List<string>();
        if (offset is not null)
        {
            parameters.Add($"offset={offset}");
        }

        if (limit is not null)
        {
            parameters.Add($"limit={limit}");
        }

        var url = parameters.Count == 0
            ? $"/saved-queries/{savedQueryId}/results"
            : $"/saved-queries/{savedQueryId}/results?{string.Join('&', parameters)}";
        return Send(HttpMethod.Get, url, null, token, ct);
    }

    /// <summary>Runs the saved query, which must succeed.</summary>
    protected async Task<QueryWorkItemsResponse> Results(Guid savedQueryId, CancellationToken ct, string? token = null, int? offset = null, int? limit = null)
    {
        var response = await GetResults(savedQueryId, ct, token, offset, limit);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        return (await response.Content.ReadFromJsonAsync<QueryWorkItemsResponse>(ApiFixture.JsonOptions, ct))!;
    }

    protected static string UniqueName(string prefix = "Query") => $"{prefix}-{Guid.NewGuid()}";

    protected static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string errorCode, CancellationToken ct)
    {
        Assert.Equal(status, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(errorCode, error!.ErrorCode);
    }
}
