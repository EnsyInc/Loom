using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class UpdateSavedQueryTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task Update_OwnQuery_Returns200AndPersistsEveryPart()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);
        var newName = UniqueName("Renamed");
        var filter = new WorkItemFilterRequest(Sprint: new SprintFilterRequest(Backlog: true));
        var sort = new WorkItemSortRequest(WorkItemSortBy.Number);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{created.Id}",
            new SaveQueryRequest(newName, project.Id, IsShared: true, filter, sort),
            ApiFixture.JsonOptions,
            ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fetched = (await (await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct)).Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(newName, fetched.Name);
        Assert.Equal(project.Id, fetched.ProjectId);
        Assert.True(fetched.IsShared);
        Assert.True(fetched.Filter.Sprint!.Backlog);
        Assert.Equal(WorkItemSortBy.Number, fetched.Sort!.By);
        Assert.Equal(SortDirection.Asc, fetched.Sort.Direction);
    }

    [Fact]
    public async Task Update_AnotherUsersSharedQuery_Returns403AndLeavesItUnchanged()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct, other.Token);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{created.Id}",
            new SaveQueryRequest(UniqueName("Hijacked"), null, IsShared: true, null),
            ApiFixture.JsonOptions,
            ct);

        await AssertError(response, HttpStatusCode.Forbidden, "SavedQueryNotOwner", ct);
        var fetched = (await (await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct)).Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(created.Name, fetched.Name);
    }

    [Fact]
    public async Task Update_AnotherUsersPrivateQuery_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct, other.Token);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{created.Id}",
            new SaveQueryRequest(UniqueName(), null, IsShared: false, null),
            ApiFixture.JsonOptions,
            ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task Update_NonExistent_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{Guid.NewGuid()}",
            new SaveQueryRequest(UniqueName(), null, IsShared: false, null),
            ApiFixture.JsonOptions,
            ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task Update_UnknownProject_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{created.Id}",
            new SaveQueryRequest(created.Name, Guid.NewGuid(), IsShared: false, null),
            ApiFixture.JsonOptions,
            ct);

        await AssertError(response, HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }

    [Fact]
    public async Task Update_NameOfAnotherOwnQuery_Returns409()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);
        var second = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{second.Id}",
            new SaveQueryRequest(first.Name, null, IsShared: false, null),
            ApiFixture.JsonOptions,
            ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal("SavedQueryNameAlreadyExists", error.ErrorCode);
        Assert.Equal(first.Id.ToString(), error.Parameters["ExistingSavedQueryId"]);
    }

    [Fact]
    public async Task Update_InvalidSort_Returns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/saved-queries/{created.Id}",
            new SaveQueryRequest(created.Name, null, IsShared: false, null, new WorkItemSortRequest(WorkItemSortBy.Field, Guid.NewGuid())),
            ApiFixture.JsonOptions,
            ct);

        await AssertValidationError(response, "Sort.FieldId", ct);
    }
}
