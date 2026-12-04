using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

[Collection(ApiCollectionDefinition.Name)]
public sealed class SetParentTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task SetParent_ValidParentInSameProject_SetsParent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var child = await CreateWorkItem(project.Id, type.Id, "Child", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{child.Id}/parent", new SetWorkItemParentRequest(parent.Id), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(parent.Id, updated!.ParentId);
    }

    [Fact]
    public async Task SetParent_NullParentId_ClearsParent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var child = await CreateWorkItem(project.Id, type.Id, "Child", parentId: parent.Id, ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{child.Id}/parent", new SetWorkItemParentRequest(null), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct);
        Assert.Null(updated!.ParentId);
    }

    [Fact]
    public async Task SetParent_ItemAsItsOwnParent_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/parent", new SetWorkItemParentRequest(item.Id), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemCannotBeItsOwnParent", error!.ErrorCode);
    }

    [Fact]
    public async Task SetParent_ParentInDifferentProject_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var parentInA = await CreateWorkItem(projectA.Id, typeA.Id, "Parent in A", ct: ct);
        var itemInB = await CreateWorkItem(projectB.Id, typeB.Id, "Item in B", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{itemInB.Id}/parent", new SetWorkItemParentRequest(parentInA.Id), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ParentMustBeInSameProject", error!.ErrorCode);
    }

    [Fact]
    public async Task SetParent_WouldCreateCycle_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var itemA = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var itemB = await CreateWorkItem(project.Id, type.Id, "B", parentId: itemA.Id, ct: ct);

        // A is already B's parent; making B the parent of A would create a cycle.
        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{itemA.Id}/parent", new SetWorkItemParentRequest(itemB.Id), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ParentCycleDetected", error!.ErrorCode);
    }

    [Fact]
    public async Task SetParent_UnknownParentId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/parent", new SetWorkItemParentRequest(Guid.NewGuid()), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task SetParent_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/work-items/{Guid.NewGuid()}/parent", ct);
    }
}
