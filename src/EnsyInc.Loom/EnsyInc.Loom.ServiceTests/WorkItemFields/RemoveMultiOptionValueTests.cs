using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemFields;

[Collection(ApiCollectionDefinition.Name)]
public sealed class RemoveMultiOptionValueTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task RemoveMultiOptionValue_SelectedOption_Deselects()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", null, ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Empty(list!.FieldValues);
    }

    [Fact]
    public async Task RemoveMultiOptionValue_NotSelected_StillReturnsNoContent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task RemoveMultiOptionValue_OneOfTwoSelectedOptions_OnlyRemovesThatOne()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var optionA = await CreateOption(field.Id, $"opt-a-{Guid.NewGuid()}", 1, ct);
        var optionB = await CreateOption(field.Id, $"opt-b-{Guid.NewGuid()}", 2, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{optionA.Id}", null, ct);
        await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{optionB.Id}", null, ct);

        await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{optionA.Id}", ct);

        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        var remaining = Assert.Single(list!.FieldValues);
        Assert.Equal(optionB.Id, remaining.ValueOptionId);
    }

    [Fact]
    public async Task RemoveMultiOptionValue_LastOptionOfRequiredField_ReturnsBadRequestAndKeepsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: true, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(
            project.Id,
            type.Id,
            "An item",
            fieldValues: [new WorkItemFieldValueRequest(field.Id, null, null, null, null, option.Id, null)],
            ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("RequiredFieldCannotBeCleared", error!.ErrorCode);
        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(option.Id, Assert.Single(list!.FieldValues).ValueOptionId);
    }

    [Fact]
    public async Task RemoveMultiOptionValue_OneOfTwoOptionsOfRequiredField_Deselects()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: true, defaultValue: null, ct);
        var optionA = await CreateOption(field.Id, $"opt-a-{Guid.NewGuid()}", 1, ct);
        var optionB = await CreateOption(field.Id, $"opt-b-{Guid.NewGuid()}", 2, ct);
        var item = await CreateWorkItem(
            project.Id,
            type.Id,
            "An item",
            fieldValues:
            [
                new WorkItemFieldValueRequest(field.Id, null, null, null, null, optionA.Id, null),
                new WorkItemFieldValueRequest(field.Id, null, null, null, null, optionB.Id, null),
            ],
            ct: ct);

        var response = await Fixture.Client.DeleteAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{optionA.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(optionB.Id, Assert.Single(list!.FieldValues).ValueOptionId);
    }

    [Fact]
    public async Task RemoveMultiOptionValue_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(
            Fixture, HttpMethod.Delete, $"/work-items/{Guid.NewGuid()}/fields/{Guid.NewGuid()}/options/{Guid.NewGuid()}", ct);
    }
}
