using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemFields;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetFieldValuesTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task GetFieldValues_ItemWithValues_ReturnsThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var created = await CreateWorkItem(
            project.Id,
            type.Id,
            "An item",
            fieldValues: [new WorkItemFieldValueRequest(field.Id, "High", null, null, null, null, null)],
            ct: ct);

        var response = await Fixture.Client.GetAsync($"/work-items/{created.Id}/fields", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        var value = Assert.Single(body!.FieldValues);
        Assert.Equal(field.Id, value.FieldId);
        Assert.Equal("High", value.ValueText);
    }

    [Fact]
    public async Task GetFieldValues_ItemWithNoValues_ReturnsEmpty()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var created = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.GetAsync($"/work-items/{created.Id}/fields", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Empty(body!.FieldValues);
    }

    [Fact]
    public async Task GetFieldValues_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.GetAsync($"/work-items/{Guid.NewGuid()}/fields", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetFieldValues_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/work-items/{Guid.NewGuid()}/fields", ct);
    }
}
