using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CreateWorkItemTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task CreateWorkItem_ValidBody_ReturnsCreatedWithServerAssignedNumberAndInitialStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, toDo, _) = await CreateReadyProjectAndType(ct);
        var currentUserId = await GetCurrentUserId(ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(project.Id, type.Id, "First item", "Some description", 3.5m, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct);
        Assert.NotNull(created);
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/work-items/{created!.Id}", c));

        Assert.Equal(project.Id, created!.ProjectId);
        Assert.Equal(type.Id, created.TypeId);
        Assert.Equal(toDo.Id, created.StatusId);
        Assert.Equal(1, created.Number);
        Assert.Equal($"{project.Key}-1", created.Key);
        Assert.Equal(currentUserId, created.CreatedById);
        Assert.Null(created.ParentId);
        Assert.Null(created.AssignedToId);
        Assert.Equal("Some description", created.Description);
        Assert.Equal(3.5m, created.Points);

        Assert.NotNull(response.Headers.Location);
        var getResponse = await Fixture.Client.GetAsync(response.Headers.Location, ct);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    [Fact]
    public async Task CreateWorkItem_TwoItemsInSameProject_GetsSequentialNumbers()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);

        var first = await CreateWorkItem(project.Id, type.Id, "First", ct: ct);
        var second = await CreateWorkItem(project.Id, type.Id, "Second", ct: ct);

        Assert.Equal(first.Number + 1, second.Number);
        Assert.Equal($"{project.Key}-{first.Number}", first.Key);
        Assert.Equal($"{project.Key}-{second.Number}", second.Key);
    }

    [Fact]
    public async Task CreateWorkItem_WithParentAndAssignee_SetsBoth()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var assigneeId = await CreateAnotherUser(ct);

        var child = await CreateWorkItem(project.Id, type.Id, "Child", parentId: parent.Id, assignedToId: assigneeId, ct: ct);

        Assert.Equal(parent.Id, child.ParentId);
        Assert.Equal(assigneeId, child.AssignedToId);
    }

    [Fact]
    public async Task CreateWorkItem_WithRequiredFieldValue_Succeeds()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: true, defaultValue: null, ct);

        var created = await CreateWorkItem(
            project.Id,
            type.Id,
            "Has field",
            fieldValues: [new WorkItemFieldValueRequest(field.Id, "High", null, null, null, null, null)],
            ct: ct);

        var fieldValuesResponse = await Fixture.Client.GetAsync($"/work-items/{created.Id}/fields", ct);
        Assert.Equal(HttpStatusCode.OK, fieldValuesResponse.StatusCode);
        var fieldValues = await fieldValuesResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Single(fieldValues!.FieldValues);
        Assert.Equal("High", fieldValues.FieldValues.Single().ValueText);
    }

    [Fact]
    public async Task CreateWorkItem_MissingRequiredFieldValue_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: true, defaultValue: null, ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(project.Id, type.Id, "Missing field", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("RequiredFieldMissingValue", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_FieldValueTypeMismatch_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"points-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(
                project.Id,
                type.Id,
                "Mismatch",
                null,
                null,
                null,
                null,
                [new WorkItemFieldValueRequest(field.Id, "not a number", null, null, null, null, null)]),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldValueTypeMismatch", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_FieldNotOnType_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(
                project.Id,
                type.Id,
                "Bad field",
                null,
                null,
                null,
                null,
                [new WorkItemFieldValueRequest(Guid.NewGuid(), "value", null, null, null, null, null)]),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldNotInWorkItemType", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_OptionNotOnField_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"status-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(
                project.Id,
                type.Id,
                "Bad option",
                null,
                null,
                null,
                null,
                [new WorkItemFieldValueRequest(field.Id, null, null, null, null, Guid.NewGuid(), null)]),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("OptionNotValidForField", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_TypeNotOptedIntoProject_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var toDo = await CreateStatus($"To Do-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        var type = await CreateType($"Test-Type-{Guid.NewGuid()}", null, ct);
        await AddStatusToType(type.Id, toDo.Id, ct);
        await SetInitialStatus(type.Id, toDo.Id, ct);
        // Deliberately not opting the project into the type.

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(project.Id, type.Id, "Not opted in", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("TypeNotOptedIntoProject", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_TypeHasNoInitialStatus_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var type = await CreateType($"Test-Type-{Guid.NewGuid()}", null, ct);
        await OptInProjectToType(project.Id, type.Id, ct);
        // Deliberately never giving the type any statuses/initial status.

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(project.Id, type.Id, "No initial status", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("TypeHasNoInitialStatus", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_ProjectNotFound_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(Guid.NewGuid(), type.Id, "No project", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ProjectNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_ParentInDifferentProject_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var parentInA = await CreateWorkItem(projectA.Id, typeA.Id, "Parent in A", ct: ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(projectB.Id, typeB.Id, "Child in B", null, null, parentInA.Id, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ParentMustBeInSameProject", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_AssigneeNotFound_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(project.Id, type.Id, "Bad assignee", null, null, null, Guid.NewGuid(), null),
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ReferencedUserNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateWorkItem_EmptyTitle_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);

        var response = await Fixture.Client.PostAsJsonAsync(
            "/work-items",
            new CreateWorkItemRequest(project.Id, type.Id, string.Empty, null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Title", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateWorkItem_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, "/work-items", ct);
    }
}
