using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetWorkItemsTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task GetWorkItems_FilterByProject_ReturnsOnlyThatProjectsItems()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var itemA = await CreateWorkItem(projectA.Id, typeA.Id, "In A", ct: ct);
        var itemB = await CreateWorkItem(projectB.Id, typeB.Id, "In B", ct: ct);

        var response = await Fixture.Client.GetAsync($"/work-items?projectId={projectA.Id}", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GetWorkItemsResponse>(ApiFixture.JsonOptions, ct);
        Assert.Contains(body!.WorkItems, w => w.Id == itemA.Id);
        Assert.DoesNotContain(body.WorkItems, w => w.Id == itemB.Id);
    }

    [Fact]
    public async Task GetWorkItems_FilterByStatus_ReturnsOnlyItemsWithThatStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, inProgress) = await CreateReadyProjectAndType(ct);
        await CreateWorkItem(project.Id, type.Id, "Todo item", ct: ct);
        var inProgressItem = await CreateWorkItem(project.Id, type.Id, "In progress item", ct: ct);
        await Fixture.Client.PutAsJsonAsync($"/work-items/{inProgressItem.Id}/status", new TransitionWorkItemStatusRequest(inProgress.Id), ct);

        var response = await Fixture.Client.GetAsync($"/work-items?projectId={project.Id}&statusId={inProgress.Id}", ct);

        var body = await response.Content.ReadFromJsonAsync<GetWorkItemsResponse>(ApiFixture.JsonOptions, ct);
        Assert.Single(body!.WorkItems);
        Assert.Equal(inProgressItem.Id, body.WorkItems.Single().Id);
    }

    [Fact]
    public async Task GetWorkItems_FilterByAssignee_ReturnsOnlyItemsAssignedToThatUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var assigneeId = await CreateAnotherUser(ct);
        var assigned = await CreateWorkItem(project.Id, type.Id, "Assigned", assignedToId: assigneeId, ct: ct);
        await CreateWorkItem(project.Id, type.Id, "Unassigned", ct: ct);

        var response = await Fixture.Client.GetAsync($"/work-items?projectId={project.Id}&assignedToId={assigneeId}", ct);

        var body = await response.Content.ReadFromJsonAsync<GetWorkItemsResponse>(ApiFixture.JsonOptions, ct);
        Assert.Single(body!.WorkItems);
        Assert.Equal(assigned.Id, body.WorkItems.Single().Id);
    }

    [Fact]
    public async Task GetWorkItems_FilterByType_ReturnsOnlyItemsOfThatType()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var toDo = await CreateStatus($"To Do-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        var typeB = await CreateType($"Test-Type-{Guid.NewGuid()}", null, ct);
        await AddStatusToType(typeB.Id, toDo.Id, ct);
        await SetInitialStatus(typeB.Id, toDo.Id, ct);
        await OptInProjectToType(project.Id, typeB.Id, ct);

        await CreateWorkItem(project.Id, typeA.Id, "Type A item", ct: ct);
        var itemB = await CreateWorkItem(project.Id, typeB.Id, "Type B item", ct: ct);

        var response = await Fixture.Client.GetAsync($"/work-items?projectId={project.Id}&typeId={typeB.Id}", ct);

        var body = await response.Content.ReadFromJsonAsync<GetWorkItemsResponse>(ApiFixture.JsonOptions, ct);
        Assert.Single(body!.WorkItems);
        Assert.Equal(itemB.Id, body.WorkItems.Single().Id);
    }

    [Fact]
    public async Task GetWorkItems_DefaultOrder_IsByStatusCategoryThenStatusName()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, inProgress) = await CreateReadyProjectAndType(ct);
        var inProgressItem = await CreateWorkItem(project.Id, type.Id, "In progress item", ct: ct);
        await Fixture.Client.PutAsJsonAsync($"/work-items/{inProgressItem.Id}/status", new TransitionWorkItemStatusRequest(inProgress.Id), ct);
        var todoItem = await CreateWorkItem(project.Id, type.Id, "Todo item", ct: ct);

        var response = await Fixture.Client.GetAsync($"/work-items?projectId={project.Id}", ct);

        var body = await response.Content.ReadFromJsonAsync<GetWorkItemsResponse>(ApiFixture.JsonOptions, ct);
        var ids = body!.WorkItems.Select(w => w.Id).ToList();
        Assert.True(ids.IndexOf(todoItem.Id) < ids.IndexOf(inProgressItem.Id));
    }

    [Fact]
    public async Task GetWorkItems_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, "/work-items", ct);
    }
}
