using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CreateSavedQueryTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task Create_ValidQuery_Returns201WithLocationAndBody()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"text-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var me = await GetCurrentUserId(ct);
        var name = UniqueName();
        var filter = new WorkItemFilterRequest(
            StatusCategories: [StatusCategory.ToDo],
            Assignee: new AssigneeFilterRequest(Me: true),
            Fields: [new FieldConditionRequest(field.Id, FieldConditionOp.Contains, ["abc"])]);
        var sort = new WorkItemSortRequest(WorkItemSortBy.Title, Direction: SortDirection.Desc);

        var response = await PostSavedQuery(new SaveQueryRequest(name, project.Id, IsShared: true, filter, sort), ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal($"/saved-queries/{body.Id}", response.Headers.Location!.AbsolutePath);
        Assert.Equal(name, body.Name);
        Assert.Equal(me, body.OwnerId);
        Assert.Equal(project.Id, body.ProjectId);
        Assert.True(body.IsShared);
        Assert.True(body.IsMine);
        Assert.Equal([StatusCategory.ToDo], body.Filter.StatusCategories!);
        Assert.True(body.Filter.Assignee!.Me);
        var condition = Assert.Single(body.Filter.Fields!);
        Assert.Equal(field.Id, condition.FieldId);
        Assert.Equal(FieldConditionOp.Contains, condition.Op);
        Assert.Equal(["abc"], condition.Values!);
        Assert.Equal(WorkItemSortBy.Title, body.Sort!.By);
        Assert.Equal(SortDirection.Desc, body.Sort.Direction);
    }

    [Fact]
    public async Task Create_NoFilterNoProject_Returns201MatchingEverything()
    {
        var ct = TestContext.Current.CancellationToken;

        var body = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        Assert.Null(body.ProjectId);
        Assert.False(body.IsShared);
        Assert.Null(body.Sort);
        Assert.Null(body.Filter.ProjectIds);
        Assert.Null(body.Filter.Fields);
    }

    [Fact]
    public async Task Create_MissingName_Returns400()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await PostSavedQuery(new SaveQueryRequest("", null, IsShared: false, null), ct);

        await AssertValidationError(response, "Name", ct);
    }

    [Fact]
    public async Task Create_MalformedFilter_Returns400()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await PostSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, new WorkItemFilterRequest(ProjectIds: [])), ct);

        await AssertValidationError(response, "Filter.ProjectIds", ct);
    }

    [Fact]
    public async Task Create_ConditionNotValidForField_Returns400WithConditionKey()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"text-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var filter = new WorkItemFilterRequest(Fields: [new FieldConditionRequest(field.Id, FieldConditionOp.Gte, ["5"])]);

        var response = await PostSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, filter), ct);

        await AssertValidationError(response, "Filter.Fields[0].Op", ct);
    }

    [Fact]
    public async Task Create_UnknownField_Returns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var filter = new WorkItemFilterRequest(Fields: [new FieldConditionRequest(Guid.NewGuid(), FieldConditionOp.IsEmpty)]);

        var response = await PostSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, filter), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_UnknownProject_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await PostSavedQuery(new SaveQueryRequest(UniqueName(), Guid.NewGuid(), IsShared: false, null), ct);

        await AssertError(response, HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }

    [Fact]
    public async Task Create_NameTakenByOwnQuery_Returns409WithExistingId()
    {
        var ct = TestContext.Current.CancellationToken;
        var name = UniqueName();
        var existing = await CreateSavedQuery(new SaveQueryRequest(name, null, IsShared: false, null), ct);

        var response = await PostSavedQuery(new SaveQueryRequest(name, null, IsShared: true, null), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal("SavedQueryNameAlreadyExists", error.ErrorCode);
        Assert.Equal(existing.Id.ToString(), error.Parameters["ExistingSavedQueryId"]);
    }

    [Fact]
    public async Task Create_NameTakenByAnotherUsersQuery_Returns201()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var name = UniqueName();
        await CreateSavedQuery(new SaveQueryRequest(name, null, IsShared: true, null), ct, other.Token);

        var mine = await CreateSavedQuery(new SaveQueryRequest(name, null, IsShared: true, null), ct);

        Assert.Equal(name, mine.Name);
        Assert.True(mine.IsMine);
    }

    [Fact]
    public async Task Create_NameOfDeletedQuery_Returns201()
    {
        var ct = TestContext.Current.CancellationToken;
        var name = UniqueName();
        var deleted = await CreateSavedQuery(new SaveQueryRequest(name, null, IsShared: false, null), ct);
        (await Fixture.Client.DeleteAsync($"/saved-queries/{deleted.Id}", ct)).EnsureSuccessStatusCode();

        var recreated = await CreateSavedQuery(new SaveQueryRequest(name, null, IsShared: false, null), ct);

        Assert.NotEqual(deleted.Id, recreated.Id);
    }
}
