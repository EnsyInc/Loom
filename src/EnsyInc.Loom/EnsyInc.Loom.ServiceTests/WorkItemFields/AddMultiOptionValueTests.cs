using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemFields;

[Collection(ApiCollectionDefinition.Name)]
public sealed class AddMultiOptionValueTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task AddMultiOptionValue_ValidOption_SelectsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", null, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GetWorkItemFieldValueResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(field.Id, body!.FieldId);
        Assert.Equal(option.Id, body.ValueOptionId);
    }

    [Fact]
    public async Task AddMultiOptionValue_TwoOptionsOnSameField_BothSelected()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var optionA = await CreateOption(field.Id, $"opt-a-{Guid.NewGuid()}", 1, ct);
        var optionB = await CreateOption(field.Id, $"opt-b-{Guid.NewGuid()}", 2, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{optionA.Id}", null, ct);
        await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{optionB.Id}", null, ct);

        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        var selectedOptions = list!.FieldValues.Select(v => v.ValueOptionId).ToHashSet();
        Assert.Contains(optionA.Id, selectedOptions);
        Assert.Contains(optionB.Id, selectedOptions);
    }

    [Fact]
    public async Task AddMultiOptionValue_AlreadySelected_IsIdempotent()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        var first = await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", null, ct);
        var firstBody = await first.Content.ReadFromJsonAsync<GetWorkItemFieldValueResponse>(ApiFixture.JsonOptions, ct);

        var second = await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", null, ct);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondBody = await second.Content.ReadFromJsonAsync<GetWorkItemFieldValueResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(firstBody!.Id, secondBody!.Id);

        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Single(list!.FieldValues);
    }

    [Fact]
    public async Task AddMultiOptionValue_OptionNotOnField_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{Guid.NewGuid()}", null, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("OptionNotValidForField", error!.ErrorCode);
    }

    [Fact]
    public async Task AddMultiOptionValue_FieldIsNotMultiOption_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"status-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsync($"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}", null, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldValueTypeMismatch", error!.ErrorCode);
    }

    [Fact]
    public async Task AddMultiOptionValue_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PutAsync($"/work-items/{Guid.NewGuid()}/fields/{Guid.NewGuid()}/options/{Guid.NewGuid()}", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task AddMultiOptionValue_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(
            Fixture, HttpMethod.Put, $"/work-items/{Guid.NewGuid()}/fields/{Guid.NewGuid()}/options/{Guid.NewGuid()}", ct);
    }
}
