using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.Sprints;

namespace EnsyInc.Loom.ServiceTests.WorkItemQueries;

/// <summary>
/// Shared setup for work item query tests: running a query, and setting the custom field values the
/// field conditions match on. Builds on <see cref="SprintsApiTestBase"/> for the sprint filters.
/// </summary>
public abstract class WorkItemQueriesApiTestBase(ApiFixture fixture) : SprintsApiTestBase(fixture)
{
    /// <summary>Posts the query as-is, with enums as strings (as the API serializes them).</summary>
    protected Task<HttpResponseMessage> PostQuery(QueryWorkItemsRequest request, CancellationToken ct, int? offset = null, int? limit = null)
    {
        var parameters = new List<string>();
        if (offset is not null)
        {
            parameters.Add($"offset={offset}");
        }

        if (limit is not null)
        {
            parameters.Add($"limit={limit}");
        }

        var url = parameters.Count == 0 ? "/work-items/query" : $"/work-items/query?{string.Join('&', parameters)}";
        return Fixture.Client.PostAsJsonAsync(url, request, ApiFixture.JsonOptions, ct);
    }

    /// <summary>Runs the query, which must succeed.</summary>
    protected async Task<QueryWorkItemsResponse> Query(WorkItemFilterRequest? filter, CancellationToken ct, WorkItemSortRequest? sort = null, int? offset = null, int? limit = null)
    {
        var response = await PostQuery(new QueryWorkItemsRequest(filter, sort), ct, offset, limit);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Expected 200, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");
        return (await response.Content.ReadFromJsonAsync<QueryWorkItemsResponse>(ApiFixture.JsonOptions, ct))!;
    }

    /// <summary>The ids of the query's items, in result order.</summary>
    protected async Task<IReadOnlyList<Guid>> QueryIds(WorkItemFilterRequest? filter, CancellationToken ct, WorkItemSortRequest? sort = null)
        => (await Query(filter, ct, sort)).Items.Select(i => i.Id).ToList();

    protected async Task SetFieldValue(Guid workItemId, Guid fieldId, SetWorkItemFieldValueRequest value, CancellationToken ct)
    {
        var response = await Fixture.Client.PutAsJsonAsync($"/work-items/{workItemId}/fields/{fieldId}", value, ct);
        response.EnsureSuccessStatusCode();
    }

    protected async Task AddMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct)
    {
        var response = await Fixture.Client.PutAsync($"/work-items/{workItemId}/fields/{fieldId}/options/{optionId}", null, ct);
        response.EnsureSuccessStatusCode();
    }

    protected static SetWorkItemFieldValueRequest TextValue(string value) => new(value, null, null, null, null, null);

    protected static SetWorkItemFieldValueRequest NumberValue(decimal value) => new(null, value, null, null, null, null);

    protected static SetWorkItemFieldValueRequest DateValue(DateTime value) => new(null, null, value, null, null, null);

    protected static SetWorkItemFieldValueRequest BoolValue(bool value) => new(null, null, null, value, null, null);

    protected static SetWorkItemFieldValueRequest OptionValue(Guid optionId) => new(null, null, null, null, optionId, null);

    protected static SetWorkItemFieldValueRequest UserValue(Guid userId) => new(null, null, null, null, null, userId);

    protected static async Task AssertValidationError(HttpResponseMessage response, string key, CancellationToken ct)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains(key, error.Parameters.Keys);
    }
}
