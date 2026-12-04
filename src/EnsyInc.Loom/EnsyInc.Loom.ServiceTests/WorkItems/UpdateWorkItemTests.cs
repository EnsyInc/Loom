using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

[Collection(ApiCollectionDefinition.Name)]
public sealed class UpdateWorkItemTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task UpdateWorkItem_ValidBody_ReturnsUpdatedWorkItem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "Original title", ct: ct);
        var assigneeId = await CreateAnotherUser(ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{created.Id}",
            new UpdateWorkItemRequest("New title", "New description", 5m, assigneeId),
            ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("New title", updated!.Title);
        Assert.Equal("New description", updated.Description);
        Assert.Equal(5m, updated.Points);
        Assert.Equal(assigneeId, updated.AssignedToId);
        // Immutable via this endpoint.
        Assert.Equal(created.Number, updated.Number);
        Assert.Equal(created.StatusId, updated.StatusId);
    }

    [Fact]
    public async Task UpdateWorkItem_UnknownId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{Guid.NewGuid()}",
            new UpdateWorkItemRequest("Title", null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task UpdateWorkItem_AssigneeNotFound_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{created.Id}",
            new UpdateWorkItemRequest("Title", null, null, Guid.NewGuid()),
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ReferencedUserNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task UpdateWorkItem_EmptyTitle_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{created.Id}",
            new UpdateWorkItemRequest(string.Empty, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Title", error.Parameters.Keys);
    }

    [Fact]
    public async Task UpdateWorkItem_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/work-items/{Guid.NewGuid()}", ct);
    }
}
