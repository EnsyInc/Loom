using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItems;

/// <summary>
/// Deleting a project leaves its work items in place, but they count as gone: reads (as a site admin, who still
/// "sees" every project id) neither list nor return them.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class DeletedProjectWorkItemsTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task ReadWorkItems_ProjectDeleted_ItemsTreatedAsGone()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, $"Item-{Guid.NewGuid()}", ct: ct);
        var filter = new WorkItemFilterRequest(TypeIds: [type.Id]);
        var savedQuery = await SaveQuery(filter, ct);

        Assert.Equal(HttpStatusCode.NoContent, (await Fixture.Client.DeleteAsync($"/projects/{project.Id}", ct)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Fixture.Client.GetAsync($"/work-items/{item.Id}", ct)).StatusCode);

        var listResponse = await Fixture.Client.GetAsync("/work-items", ct);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = (await listResponse.Content.ReadFromJsonAsync<GetWorkItemsResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.DoesNotContain(list.WorkItems, w => w.Id == item.Id);

        var queryResponse = await Fixture.Client.PostAsJsonAsync("/work-items/query", new QueryWorkItemsRequest(filter), ct);
        Assert.Equal(HttpStatusCode.OK, queryResponse.StatusCode);
        var query = (await queryResponse.Content.ReadFromJsonAsync<QueryWorkItemsResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(0, query.Total);
        Assert.Empty(query.Items);

        var resultsResponse = await Fixture.Client.GetAsync($"/saved-queries/{savedQuery.Id}/results", ct);
        Assert.Equal(HttpStatusCode.OK, resultsResponse.StatusCode);
        var results = (await resultsResponse.Content.ReadFromJsonAsync<QueryWorkItemsResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(0, results.Total);
    }

    private async Task<GetSavedQueryResponse> SaveQuery(WorkItemFilterRequest filter, CancellationToken ct)
    {
        var response = await Fixture.Client.PostAsJsonAsync("/saved-queries", new SaveQueryRequest($"Query-{Guid.NewGuid()}", null, IsShared: false, filter), ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = (await response.Content.ReadFromJsonAsync<GetSavedQueryResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/saved-queries/{saved.Id}", c));
        return saved;
    }
}
