using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// The shared configuration (work item types, statuses, type workflows, fields, options and relationship types)
/// can only be changed by site admins: every mutation returns 403 for a signed-in user without the
/// <c>Loom.Admin</c> role and leaves the data as it was, while every read still works for them.
/// The default test user is a site admin, so the setup data here is created as them.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class SiteAdminOnlyTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task Statuses_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var status = await CreateStatus($"Status-{Guid.NewGuid()}", StatusCategory.ToDo, ct);

        await AssertForbidden(HttpMethod.Post, "/statuses", new CreateStatusRequest($"Status-{Guid.NewGuid()}", StatusCategory.ToDo), token, ct);
        await AssertForbidden(HttpMethod.Put, $"/statuses/{status.Id}", new UpdateStatusRequest("Renamed", StatusCategory.Done), token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/statuses/{status.Id}", null, token, ct);

        await AssertOk(HttpMethod.Get, "/statuses", token, ct);
        var unchanged = await AssertOk(HttpMethod.Get, $"/statuses/{status.Id}", token, ct);
        Assert.Equal(status.Name, (await unchanged.Content.ReadFromJsonAsync<GetStatusResponse>(ApiFixture.JsonOptions, ct))!.Name);
    }

    [Fact]
    public async Task WorkItemTypes_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var type = await CreateType($"Type-{Guid.NewGuid()}", null, ct);
        var status = await CreateStatus($"Status-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        await AddStatusToType(type.Id, status.Id, ct);

        await AssertForbidden(HttpMethod.Post, "/work-item-types", new CreateWorkItemTypeRequest($"Type-{Guid.NewGuid()}", null), token, ct);
        await AssertForbidden(HttpMethod.Put, $"/work-item-types/{type.Id}", new UpdateWorkItemTypeRequest("Renamed", null), token, ct);
        await AssertForbidden(HttpMethod.Put, $"/work-item-types/{type.Id}/initial-status", new SetInitialStatusRequest(status.Id), token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/work-item-types/{type.Id}", null, token, ct);

        await AssertOk(HttpMethod.Get, "/work-item-types", token, ct);
        var unchanged = (await (await AssertOk(HttpMethod.Get, $"/work-item-types/{type.Id}", token, ct)).Content.ReadFromJsonAsync<GetWorkItemTypeResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(type.Name, unchanged.Name);
        Assert.Null(unchanged.InitialStatusId);
    }

    [Fact]
    public async Task TypeStatuses_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var type = await CreateType($"Type-{Guid.NewGuid()}", null, ct);
        var used = await CreateStatus($"Status-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        var unused = await CreateStatus($"Status-{Guid.NewGuid()}", StatusCategory.Done, ct);
        await AddStatusToType(type.Id, used.Id, ct);

        await AssertForbidden(HttpMethod.Put, $"/work-item-types/{type.Id}/statuses/{unused.Id}", null, token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/work-item-types/{type.Id}/statuses/{used.Id}", null, token, ct);

        var statuses = (await (await AssertOk(HttpMethod.Get, $"/work-item-types/{type.Id}/statuses", token, ct)).Content.ReadFromJsonAsync<GetStatusesResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal([used.Id], statuses.Statuses.Select(s => s.Id));
    }

    [Fact]
    public async Task Transitions_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var type = await CreateType($"Type-{Guid.NewGuid()}", null, ct);
        var from = await CreateStatus($"Status-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        var to = await CreateStatus($"Status-{Guid.NewGuid()}", StatusCategory.Done, ct);
        await AddStatusToType(type.Id, from.Id, ct);
        await AddStatusToType(type.Id, to.Id, ct);
        var transition = await CreateTransition(type.Id, from.Id, to.Id, ct);

        await AssertForbidden(HttpMethod.Post, $"/work-item-types/{type.Id}/transitions", new CreateStatusTransitionRequest(to.Id, from.Id), token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/work-item-types/{type.Id}/transitions/{transition.Id}", null, token, ct);

        var transitions = (await (await AssertOk(HttpMethod.Get, $"/work-item-types/{type.Id}/transitions", token, ct)).Content.ReadFromJsonAsync<GetStatusTransitionsResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal([transition.Id], transitions.Transitions.Select(t => t.Id));
    }

    [Fact]
    public async Task Fields_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var type = await CreateType($"Type-{Guid.NewGuid()}", null, ct);
        var field = await CreateField(type.Id, "points", WorkItemFieldDataType.Number, false, null, ct);

        await AssertForbidden(HttpMethod.Post, $"/work-item-types/{type.Id}/fields", new CreateWorkItemFieldRequest("other", "Other", WorkItemFieldDataType.Text, false, null), token, ct);
        await AssertForbidden(HttpMethod.Put, $"/work-item-types/{type.Id}/fields/{field.Id}", new UpdateWorkItemFieldRequest("Renamed", false, null), token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/work-item-types/{type.Id}/fields/{field.Id}", null, token, ct);

        await AssertOk(HttpMethod.Get, $"/work-item-types/{type.Id}/fields", token, ct);
        var unchanged = (await (await AssertOk(HttpMethod.Get, $"/work-item-types/{type.Id}/fields/{field.Id}", token, ct)).Content.ReadFromJsonAsync<GetWorkItemFieldResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(field.Label, unchanged.Label);
    }

    [Fact]
    public async Task FieldOptions_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var type = await CreateType($"Type-{Guid.NewGuid()}", null, ct);
        var field = await CreateField(type.Id, "priority", WorkItemFieldDataType.Option, false, null, ct);
        var option = await CreateOption(field.Id, "high", 1, ct);

        await AssertForbidden(HttpMethod.Post, $"/fields/{field.Id}/options", new CreateFieldOptionRequest("low", "Low", 2), token, ct);
        await AssertForbidden(HttpMethod.Put, $"/fields/{field.Id}/options/{option.Id}", new UpdateFieldOptionRequest("Renamed", 5), token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/fields/{field.Id}/options/{option.Id}", null, token, ct);

        var options = (await (await AssertOk(HttpMethod.Get, $"/fields/{field.Id}/options", token, ct)).Content.ReadFromJsonAsync<GetFieldOptionsResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(option.Label, Assert.Single(options.Options).Label);
    }

    [Fact]
    public async Task RelationshipTypes_NonAdmin_MutationsForbiddenReadsAllowed()
    {
        var ct = TestContext.Current.CancellationToken;
        var token = CreateNonAdminToken();
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", "is blocked by", ct);

        await AssertForbidden(HttpMethod.Post, "/relationship-types", new CreateRelationshipTypeRequest($"relates-{Guid.NewGuid()}", null), token, ct);
        await AssertForbidden(HttpMethod.Put, $"/relationship-types/{relType.Id}", new UpdateRelationshipTypeRequest("renamed", "is renamed by"), token, ct);
        await AssertForbidden(HttpMethod.Delete, $"/relationship-types/{relType.Id}", null, token, ct);

        await AssertOk(HttpMethod.Get, "/relationship-types", token, ct);
        var unchanged = (await (await AssertOk(HttpMethod.Get, $"/relationship-types/{relType.Id}", token, ct)).Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(relType.Name, unchanged.Name);
    }

    // A non-admin is refused before the request is validated, so an invalid body (or a target that doesn't exist)
    // gets 403 rather than a 400/404 that says what the endpoint would accept.

    [Fact]
    public async Task Statuses_NonAdminInvalidBody_Returns403()
        => await AssertForbidden(HttpMethod.Post, "/statuses", new CreateStatusRequest("", StatusCategory.ToDo), CreateNonAdminToken(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task WorkItemTypes_NonAdminInvalidBody_Returns403()
        => await AssertForbidden(HttpMethod.Post, "/work-item-types", new CreateWorkItemTypeRequest("", null), CreateNonAdminToken(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task TypeStatuses_NonAdminUnknownTarget_Returns403()
        => await AssertForbidden(HttpMethod.Put, $"/work-item-types/{Guid.NewGuid()}/statuses/{Guid.NewGuid()}", null, CreateNonAdminToken(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Transitions_NonAdminInvalidBody_Returns403()
        => await AssertForbidden(HttpMethod.Post, $"/work-item-types/{Guid.NewGuid()}/transitions", new CreateStatusTransitionRequest(Guid.Empty, Guid.Empty), CreateNonAdminToken(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Fields_NonAdminInvalidBody_Returns403()
        => await AssertForbidden(HttpMethod.Post, $"/work-item-types/{Guid.NewGuid()}/fields", new CreateWorkItemFieldRequest("", "", WorkItemFieldDataType.Text, false, null), CreateNonAdminToken(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task FieldOptions_NonAdminInvalidBody_Returns403()
        => await AssertForbidden(HttpMethod.Post, $"/fields/{Guid.NewGuid()}/options", new CreateFieldOptionRequest("", "", 1), CreateNonAdminToken(), TestContext.Current.CancellationToken);

    [Fact]
    public async Task RelationshipTypes_NonAdminInvalidBody_Returns403()
        => await AssertForbidden(HttpMethod.Post, "/relationship-types", new CreateRelationshipTypeRequest("", ""), CreateNonAdminToken(), TestContext.Current.CancellationToken);

    /// <summary>Mints a token for a brand-new user without the site admin role; they are deleted on dispose.</summary>
    private string CreateNonAdminToken()
    {
        var token = Fixture.MockEntraIssuer.MintToken($"servicetests-{Guid.NewGuid()}", "NonAdmin", "User", $"{Guid.NewGuid()}@example.com");
        TrackUserCleanup(token);
        return token;
    }

    private async Task AssertForbidden(HttpMethod method, string url, object? body, string token, CancellationToken ct)
    {
        var response = await Send(method, url, body, token, ct);

        Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{method} {url}: expected 403, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("Forbidden", error!.ErrorCode);
    }

    private async Task<HttpResponseMessage> AssertOk(HttpMethod method, string url, string token, CancellationToken ct)
    {
        var response = await Send(method, url, null, token, ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{method} {url}: expected 200, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        return response;
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string url, object? body, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: ApiFixture.JsonOptions);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await Fixture.Client.SendAsync(request, ct);
    }
}
