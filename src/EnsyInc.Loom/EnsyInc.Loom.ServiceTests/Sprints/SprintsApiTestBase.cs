using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.Sprints;

/// <summary>
/// Shared setup for sprint tests. Builds on <see cref="WorkItemsApiTestBase"/>, whose cleanups run in
/// reverse creation order: a sprint is always created after its project, so its delete runs first.
/// A sprint the API refuses to delete (a closed one, or one that still has items) is cleaned up by the
/// owning project's delete, which runs later and soft-deletes all of the project's sprints.
/// </summary>
public abstract class SprintsApiTestBase(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    protected async Task<GetSprintResponse> CreateSprint(
        Guid projectId,
        string? name = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        decimal? capacity = null,
        CancellationToken ct = default)
    {
        var start = startDate ?? Today;
        var request = new CreateSprintRequest(name ?? $"Sprint-{Guid.NewGuid()}", start, endDate ?? start.AddDays(13), capacity);
        var response = await Fixture.Client.PostAsJsonAsync($"/projects/{projectId}/sprints", request, ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
        TrackSprintCleanup(body.Id);
        return body;
    }

    /// <summary>
    /// Registers a delete for a sprint created via a raw <see cref="WorkItemsApiTestBase"/> fixture
    /// call (to assert on the creation response itself) rather than <see cref="CreateSprint"/>.
    /// </summary>
    protected void TrackSprintCleanup(Guid sprintId) => TrackCleanup(c => Fixture.Client.DeleteAsync($"/sprints/{sprintId}", c));

    protected async Task<GetSprintResponse> StartSprint(Guid sprintId, CancellationToken ct)
    {
        var response = await Fixture.Client.PostAsync($"/sprints/{sprintId}/start", null, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GetSprintResponse>(ApiFixture.JsonOptions, ct))!;
    }

    protected async Task<CloseSprintResponse> CloseSprint(Guid sprintId, CancellationToken ct)
    {
        var response = await Fixture.Client.PostAsync($"/sprints/{sprintId}/close", null, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CloseSprintResponse>(ApiFixture.JsonOptions, ct))!;
    }

    /// <summary>Moves a work item into <paramref name="sprintId"/>, or to the backlog when it is null.</summary>
    protected async Task<GetWorkItemResponse> MoveToSprint(Guid workItemId, Guid? sprintId, CancellationToken ct)
    {
        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{workItemId}/sprint", new SetWorkItemSprintRequest(sprintId), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct))!;
    }

    protected async Task<GetWorkItemResponse> GetWorkItem(Guid workItemId, CancellationToken ct)
        => (await Fixture.Client.GetFromJsonAsync<GetWorkItemResponse>($"/work-items/{workItemId}", ApiFixture.JsonOptions, ct))!;

    protected async Task TransitionStatus(Guid workItemId, Guid statusId, CancellationToken ct)
    {
        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{workItemId}/status", new TransitionWorkItemStatusRequest(statusId), ct);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Like <see cref="WorkItemsApiTestBase.CreateReadyProjectAndType"/>, plus a Done-category status the
    /// type's workflow reaches straight from To Do, so a test can finish an item.
    /// </summary>
    protected async Task<(GetProjectResponse Project, GetWorkItemTypeResponse Type, GetStatusResponse Done)> CreateReadyProjectAndTypeWithDone(CancellationToken ct)
    {
        var (project, type, toDo, _) = await CreateReadyProjectAndType(ct);
        var done = await CreateStatus($"Done-{Guid.NewGuid()}", StatusCategory.Done, ct);
        await AddStatusToType(type.Id, done.Id, ct);
        await CreateTransition(type.Id, toDo.Id, done.Id, ct);
        return (project, type, done);
    }

    /// <summary>The <see cref="WorkItemRevisionProperty.Sprint"/> change of the item's latest revision.</summary>
    protected async Task<GetWorkItemRevisionChangeResponse> GetLatestSprintChange(Guid workItemId, CancellationToken ct)
    {
        var history = await GetHistory(workItemId, ct);
        return Assert.Single(history[^1].Changes, c => c.Property == WorkItemRevisionProperty.Sprint);
    }

    protected async Task<IReadOnlyList<GetSprintItemResponse>> GetSprintItems(Guid sprintId, CancellationToken ct)
    {
        var body = await Fixture.Client.GetFromJsonAsync<GetSprintItemsResponse>($"/sprints/{sprintId}/items", ApiFixture.JsonOptions, ct);
        return body!.Items.ToList();
    }

    protected async Task<IReadOnlyList<GetWorkItemSprintResponse>> GetWorkItemSprints(Guid workItemId, CancellationToken ct)
    {
        var body = await Fixture.Client.GetFromJsonAsync<GetWorkItemSprintsResponse>($"/work-items/{workItemId}/sprints", ApiFixture.JsonOptions, ct);
        return body!.Sprints.ToList();
    }

    protected async Task<IReadOnlyList<GetSprintResponse>> GetSprints(Guid projectId, CancellationToken ct)
    {
        var response = await Fixture.Client.GetAsync($"/projects/{projectId}/sprints", ct);
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<GetSprintsResponse>(ApiFixture.JsonOptions, ct))!;
        return body.Sprints.ToList();
    }
}
