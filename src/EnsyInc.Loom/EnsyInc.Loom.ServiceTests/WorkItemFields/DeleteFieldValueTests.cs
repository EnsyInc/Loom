using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemFields;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DeleteFieldValueTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteFieldValue_ExistingValue_ClearsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await Fixture.Client.PutAsJsonAsync($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest("High", null, null, null, null, null), ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Empty(list!.FieldValues);
    }

    [Fact]
    public async Task DeleteFieldValue_NoValueSet_StillReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task DeleteFieldValue_MultiOptionField_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldValueTypeMismatch", error!.ErrorCode);
    }

    [Fact]
    public async Task DeleteFieldValue_RequiredField_ReturnsBadRequestAndKeepsValue()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: true, defaultValue: null, ct);
        var item = await CreateWorkItem(
            project.Id,
            type.Id,
            "An item",
            fieldValues: [new WorkItemFieldValueRequest(field.Id, "High", null, null, null, null, null)],
            ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("RequiredFieldCannotBeCleared", error!.ErrorCode);
        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("High", Assert.Single(list!.FieldValues).ValueText);
    }

    [Fact]
    public async Task DeleteFieldValue_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/work-items/{Guid.NewGuid()}/fields/{Guid.NewGuid()}", ct);
    }
}
