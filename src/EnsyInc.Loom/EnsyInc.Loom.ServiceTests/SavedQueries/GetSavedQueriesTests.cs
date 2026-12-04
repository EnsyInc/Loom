using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSavedQueriesTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task GetAll_ReturnsOwnAndSharedButNotOthersPrivate()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var myPrivate = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);
        var othersShared = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: true, null), ct, other.Token);
        var othersPrivate = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct, other.Token);

        var queries = await GetSavedQueries(null, ct);

        Assert.True(queries.Single(q => q.Id == myPrivate.Id).IsMine);
        Assert.False(queries.Single(q => q.Id == othersShared.Id).IsMine);
        Assert.DoesNotContain(queries, q => q.Id == othersPrivate.Id);
    }

    [Fact]
    public async Task GetAll_WithProjectId_ReturnsOnlyThatProjectsQueriesOrderedByName()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var otherProject = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);
        var suffix = Guid.NewGuid();
        var beta = await CreateSavedQuery(new SaveQueryRequest($"Beta-{suffix}", project.Id, IsShared: false, null), ct);
        var alpha = await CreateSavedQuery(new SaveQueryRequest($"Alpha-{suffix}", project.Id, IsShared: true, null), ct);
        await CreateSavedQuery(new SaveQueryRequest(UniqueName(), otherProject.Id, IsShared: false, null), ct);
        await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        var queries = await GetSavedQueries(project.Id, ct);

        Assert.Equal([alpha.Id, beta.Id], queries.Select(q => q.Id));
    }

    [Fact]
    public async Task GetAll_DeletedQuery_IsNotReturned()
    {
        var ct = TestContext.Current.CancellationToken;
        var deleted = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);
        (await Fixture.Client.DeleteAsync($"/saved-queries/{deleted.Id}", ct)).EnsureSuccessStatusCode();

        var queries = await GetSavedQueries(null, ct);

        Assert.DoesNotContain(queries, q => q.Id == deleted.Id);
    }

    private async Task<IReadOnlyList<GetSavedQueryResponse>> GetSavedQueries(Guid? projectId, CancellationToken ct)
    {
        var url = projectId is null ? "/saved-queries" : $"/saved-queries?projectId={projectId}";
        var response = await Fixture.Client.GetAsync(url, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<GetSavedQueriesResponse>(ApiFixture.JsonOptions, ct))!;
        return body.SavedQueries.ToList();
    }
}
