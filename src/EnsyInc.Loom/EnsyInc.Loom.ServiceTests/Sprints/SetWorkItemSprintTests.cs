using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Sprints;

[Collection(ApiCollectionDefinition.Name)]
public sealed class SetWorkItemSprintTests(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    [Fact]
    public async Task SetSprint_PlannedSprintInSameProject_MovesItemAndRecordsSprintChange()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(sprint.Id), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(sprint.Id, updated.SprintId);
        Assert.Equal(sprint.Id, (await GetWorkItem(item.Id, ct)).SprintId);

        var change = await GetLatestSprintChange(item.Id, ct);
        Assert.Null(change.OldRefId);
        Assert.Null(change.OldValue);
        Assert.Equal(sprint.Id, change.NewRefId);
        Assert.Equal(sprint.Name, change.NewValue);
    }

    [Fact]
    public async Task SetSprint_FromOneSprintToActiveSprint_MovesItemAndRecordsBothSprints()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var from = await CreateSprint(project.Id, ct: ct);
        var to = await CreateSprint(project.Id, ct: ct);
        await StartSprint(to.Id, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await MoveToSprint(item.Id, from.Id, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(to.Id), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(to.Id, (await GetWorkItem(item.Id, ct)).SprintId);

        var change = await GetLatestSprintChange(item.Id, ct);
        Assert.Equal(from.Id, change.OldRefId);
        Assert.Equal(from.Name, change.OldValue);
        Assert.Equal(to.Id, change.NewRefId);
        Assert.Equal(to.Name, change.NewValue);
    }

    [Fact]
    public async Task SetSprint_NullSprintId_MovesItemToBacklog()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await MoveToSprint(item.Id, sprint.Id, ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(null), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Null(updated.SprintId);
        Assert.Null((await GetWorkItem(item.Id, ct)).SprintId);
        Assert.Equal(SprintExitReason.Removed, Assert.Single(await GetSprintItems(sprint.Id, ct)).ExitReason);

        var change = await GetLatestSprintChange(item.Id, ct);
        Assert.Equal(sprint.Id, change.OldRefId);
        Assert.Equal(sprint.Name, change.OldValue);
        Assert.Null(change.NewRefId);
        Assert.Null(change.NewValue);
    }

    [Fact]
    public async Task SetSprint_SprintItIsAlreadyIn_ReturnsOkAndRecordsNothing()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await MoveToSprint(item.Id, sprint.Id, ct);
        var revisionsBefore = (await GetHistory(item.Id, ct)).Count;

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(sprint.Id), ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(sprint.Id, (await GetWorkItem(item.Id, ct)).SprintId);
        Assert.Equal(revisionsBefore, (await GetHistory(item.Id, ct)).Count);
        Assert.True(Assert.Single(await GetSprintItems(sprint.Id, ct)).IsCurrent);
    }

    [Fact]
    public async Task SetSprint_SprintInAnotherProject_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var otherProject = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var otherSprint = await CreateSprint(otherProject.Id, ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(otherSprint.Id), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotInProject", error!.ErrorCode);
        Assert.Null((await GetWorkItem(item.Id, ct)).SprintId);
    }

    [Fact]
    public async Task SetSprint_ClosedSprint_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var sprint = await CreateSprint(project.Id, ct: ct);
        await StartSprint(sprint.Id, ct);
        await CloseSprint(sprint.Id, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(sprint.Id), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintClosed", error!.ErrorCode);
        Assert.Null((await GetWorkItem(item.Id, ct)).SprintId);
    }

    [Fact]
    public async Task SetSprint_UnknownSprintId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/sprint", new SetWorkItemSprintRequest(Guid.NewGuid()), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("SprintNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task SetSprint_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var sprint = await CreateSprint(project.Id, ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{Guid.NewGuid()}/sprint", new SetWorkItemSprintRequest(sprint.Id), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task SetSprint_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/work-items/{Guid.NewGuid()}/sprint", ct);
    }
}
