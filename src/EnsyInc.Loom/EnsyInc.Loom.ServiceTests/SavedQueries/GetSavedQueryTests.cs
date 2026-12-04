using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSavedQueryTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task Get_OwnPrivateQuery_Returns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        var response = await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(created.Id, body.Id);
        Assert.Equal(created.Name, body.Name);
        Assert.True(body.IsMine);
    }

    [Fact]
    public async Task Get_AnotherUsersSharedQuery_Returns200NotMine()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct, other.Token);

        var response = await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(other.Id, body.OwnerId);
        Assert.False(body.IsMine);
    }

    [Fact]
    public async Task Get_AnotherUsersPrivateQuery_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct, other.Token);

        var response = await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task Get_NonExistent_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/saved-queries/{Guid.NewGuid()}", ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task Get_AfterItsProjectIsDeleted_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var created = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), project.Id, IsShared: true, null), ct);

        (await Fixture.Client.DeleteAsync($"/projects/{project.Id}", ct)).EnsureSuccessStatusCode();
        var response = await Fixture.Client.GetAsync($"/saved-queries/{created.Id}", ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }
}
