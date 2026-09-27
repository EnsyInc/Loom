using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

[Collection(ApiCollectionDefinition.Name)]
public sealed class TransitionStatusTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task TransitionStatus_AllowedTransition_UpdatesStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, inProgress) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{created.Id}/status",
            new TransitionWorkItemStatusRequest(inProgress.Id),
            ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(inProgress.Id, updated!.StatusId);
    }

    [Fact]
    public async Task TransitionStatus_NotAnAllowedTransition_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, toDo, _) = await CreateReadyProjectAndType(ct);
        var done = await CreateStatus($"Done-{Guid.NewGuid()}", StatusCategory.Done, ct);
        await AddStatusToType(type.Id, done.Id, ct);
        // No transition created from To Do straight to Done.
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{created.Id}/status",
            new TransitionWorkItemStatusRequest(done.Id),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("InvalidStatusTransition", error!.ErrorCode);
        Assert.Equal(toDo.Id, created.StatusId);
    }

    [Fact]
    public async Task TransitionStatus_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{Guid.NewGuid()}/status",
            new TransitionWorkItemStatusRequest(Guid.NewGuid()),
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task TransitionStatus_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/work-items/{Guid.NewGuid()}/status", ct);
    }
}
