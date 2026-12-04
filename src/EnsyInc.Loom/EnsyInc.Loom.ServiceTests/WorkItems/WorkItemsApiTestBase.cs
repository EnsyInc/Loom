using System.Net.Http.Headers;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItemTemplates;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

/// <summary>
/// Shared setup for work item tests: creating work items, and assembling a fully-configured
/// project/type ready to create them against. Builds on <see cref="WorkItemTemplatesApiTestBase"/>
/// for the project/type/status/field plumbing.
/// </summary>
public abstract class WorkItemsApiTestBase(ApiFixture fixture) : WorkItemTemplatesApiTestBase(fixture)
{
    protected async Task<Guid> GetCurrentUserId(CancellationToken ct)
    {
        var response = await Fixture.Client.GetAsync("/users/me", ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!;
        return body.Id;
    }

    /// <summary>Provisions a second, distinct user (via a freshly-minted token) and returns their id.</summary>
    protected async Task<Guid> CreateAnotherUser(CancellationToken ct)
    {
        var token = Fixture.MockEntraIssuer.MintToken($"servicetests-{Guid.NewGuid()}", "Other", "User", $"{Guid.NewGuid()}@example.com");
        TrackUserCleanup(token);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await Fixture.Client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetUserResponse>(ApiFixture.JsonOptions, ct))!;
        return body.Id;
    }

    protected async Task<GetWorkItemResponse> CreateWorkItem(
        Guid projectId,
        Guid typeId,
        string title,
        string? description = null,
        decimal? points = null,
        Guid? parentId = null,
        Guid? assignedToId = null,
        IEnumerable<WorkItemFieldValueRequest>? fieldValues = null,
        CancellationToken ct = default)
    {
        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(projectId, typeId, title, description, points, parentId, assignedToId, fieldValues),
            ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/work-items/{body.Id}", c));
        return body;
    }

    /// <summary>Creates a relationship type. A null <paramref name="inverseName"/> makes it symmetric.</summary>
    protected async Task<GetRelationshipTypeResponse> CreateRelationshipType(string name, string? inverseName, CancellationToken ct)
    {
        var response = await Fixture.Client.PostAsJsonAsync("/relationship-types", new CreateRelationshipTypeRequest(name, inverseName), ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetRelationshipTypeResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/relationship-types/{body.Id}", c));
        return body;
    }

    /// <summary>
    /// Links <paramref name="sourceId"/> to <paramref name="targetId"/>. Always created after its type
    /// and both items, so the reverse-order cleanup removes it before any of them.
    /// </summary>
    protected async Task<GetWorkItemLinkResponse> CreateLink(Guid sourceId, Guid relationshipTypeId, Guid targetId, CancellationToken ct)
    {
        var response = await Fixture.Client.PostAsJsonAsync($"/work-items/{sourceId}/links", new CreateWorkItemLinkRequest(relationshipTypeId, targetId), ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetWorkItemLinkResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/work-items/{sourceId}/links/{body.Id}", c));
        return body;
    }

    protected async Task<IReadOnlyList<GetWorkItemLinkResponse>> GetLinks(Guid workItemId, CancellationToken ct)
    {
        var response = await Fixture.Client.GetAsync($"/work-items/{workItemId}/links", ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetWorkItemLinksResponse>(ApiFixture.JsonOptions, ct))!;
        return body.Links.ToList();
    }

    /// <summary>Gets the item's history, oldest revision first.</summary>
    protected async Task<IReadOnlyList<GetWorkItemRevisionResponse>> GetHistory(Guid workItemId, CancellationToken ct)
    {
        var response = await Fixture.Client.GetAsync($"/work-items/{workItemId}/history", ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetWorkItemHistoryResponse>(ApiFixture.JsonOptions, ct))!;
        return body.Revisions.ToList();
    }

    /// <summary>
    /// Creates a project and a work item type with two statuses (To Do -> In Progress, with To Do
    /// as the initial status and an allowed transition between them), opted into the project.
    /// </summary>
    protected async Task<(GetProjectResponse Project, GetWorkItemTypeResponse Type, GetStatusResponse ToDo, GetStatusResponse InProgress)> CreateReadyProjectAndType(CancellationToken ct)
    {
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var toDo = await CreateStatus($"To Do-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        var inProgress = await CreateStatus($"In Progress-{Guid.NewGuid()}", StatusCategory.InProgress, ct);
        var type = await CreateType($"Test-Type-{Guid.NewGuid()}", null, ct);

        await AddStatusToType(type.Id, toDo.Id, ct);
        await AddStatusToType(type.Id, inProgress.Id, ct);
        await SetInitialStatus(type.Id, toDo.Id, ct);
        await CreateTransition(type.Id, toDo.Id, inProgress.Id, ct);
        await OptInProjectToType(project.Id, type.Id, ct);

        return (project, type, toDo, inProgress);
    }
}
