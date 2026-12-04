using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.ProjectMembers;

/// <summary>
/// Shared setup for the project member tests: users without the site admin role (deleted on dispose), projects
/// created as them (so they become its Admin), and sending requests as a given user. Projects are deleted on dispose
/// by the default test user, a site admin. Builds on <see cref="WorkItemsApiTestBase"/> so the permission tests can
/// also set up work items.
/// </summary>
public abstract class ProjectMembersApiTestBase(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    /// <summary>A signed-in user without the site admin role: their id, and a bearer token to send requests as them.</summary>
    protected sealed record TestUser(Guid Id, string Token);

    /// <summary>Provisions a new user without the site admin role.</summary>
    protected async Task<TestUser> CreateUser(CancellationToken ct, string firstName = "Member", string lastName = "User")
    {
        var token = Fixture.MockEntraIssuer.MintToken($"servicetests-{Guid.NewGuid()}", firstName, lastName, $"{Guid.NewGuid()}@example.com", isSiteAdmin: false);
        TrackUserCleanup(token);
        var response = await Send(HttpMethod.Get, "/users/me", null, token, ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!;
        return new TestUser(body.Id, token);
    }

    /// <summary>Creates a project as the user <paramref name="token"/> belongs to (default: the test user), who becomes its Admin.</summary>
    protected async Task<GetProjectResponse> CreateProjectAs(string? token, CancellationToken ct)
    {
        var key = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var response = await Send(HttpMethod.Post, "/projects", new CreateProjectRequest($"Project-{Guid.NewGuid()}", key), token, ct);
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"Expected 201, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        var body = (await response.Content.ReadFromJsonAsync<GetProjectResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/projects/{body.Id}", c));
        return body;
    }

    protected Task<HttpResponseMessage> PutMember(Guid projectId, Guid userId, ProjectRole role, string? token, CancellationToken ct)
        => Send(HttpMethod.Put, $"/projects/{projectId}/members/{userId}", new SetProjectMemberRequest(role), token, ct);

    /// <summary>Adds or changes a member, which must succeed, as the user <paramref name="token"/> belongs to (default: the test user).</summary>
    protected async Task AddMember(Guid projectId, Guid userId, ProjectRole role, CancellationToken ct, string? token = null)
    {
        var response = await PutMember(projectId, userId, role, token, ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
    }

    /// <summary>Lists the project's members, which must succeed, as the test user (a site admin).</summary>
    protected async Task<IReadOnlyList<GetProjectMemberResponse>> GetMembers(Guid projectId, CancellationToken ct)
    {
        var response = await Fixture.Client.GetAsync($"/projects/{projectId}/members", ct);
        response.EnsureSuccessStatusCode();
        return [.. (await response.Content.ReadFromJsonAsync<GetProjectMembersResponse>(ApiFixture.JsonOptions, ct))!.Members];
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

    protected static async Task AssertError(HttpResponseMessage response, HttpStatusCode status, string errorCode, CancellationToken ct)
    {
        Assert.True(response.StatusCode == status, $"Expected {(int)status}, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(errorCode, error!.ErrorCode);
    }
}
