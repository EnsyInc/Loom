using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemFields;

[Collection(ApiCollectionDefinition.Name)]
public sealed class SetFieldValueTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task SetFieldValue_NewValue_CreatesIt()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest("High", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<GetWorkItemFieldValueResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(item.Id, body!.WorkItemId);
        Assert.Equal(field.Id, body.FieldId);
        Assert.Equal("High", body.ValueText);
    }

    [Fact]
    public async Task SetFieldValue_ExistingValue_UpsertsInPlace()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);
        var first = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest("High", null, null, null, null, null),
            ct);
        var firstBody = await first.Content.ReadFromJsonAsync<GetWorkItemFieldValueResponse>(ApiFixture.JsonOptions, ct);

        var second = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest("Low", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondBody = await second.Content.ReadFromJsonAsync<GetWorkItemFieldValueResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(firstBody!.Id, secondBody!.Id);
        Assert.Equal("Low", secondBody.ValueText);

        var listResponse = await Fixture.Client.GetAsync($"/work-items/{item.Id}/fields", ct);
        var list = await listResponse.Content.ReadFromJsonAsync<GetWorkItemFieldValuesResponse>(ApiFixture.JsonOptions, ct);
        Assert.Single(list!.FieldValues);
    }

    [Fact]
    public async Task SetFieldValue_TypeMismatch_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"points-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest("not a number", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldValueTypeMismatch", error!.ErrorCode);
    }

    [Fact]
    public async Task SetFieldValue_MultiOptionField_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest(null, null, null, null, option.Id, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldValueTypeMismatch", error!.ErrorCode);
    }

    [Fact]
    public async Task SetFieldValue_OptionNotOnField_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"status-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest(null, null, null, null, Guid.NewGuid(), null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("OptionNotValidForField", error!.ErrorCode);
    }

    [Fact]
    public async Task SetFieldValue_FieldNotOnType_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{Guid.NewGuid()}",
            new SetWorkItemFieldValueRequest("value", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("FieldNotInWorkItemType", error!.ErrorCode);
    }

    [Fact]
    public async Task SetFieldValue_NoValuesSet_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "An item", ct: ct);

        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{item.Id}/fields/{field.Id}",
            new SetWorkItemFieldValueRequest(null, null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
    }

    [Fact]
    public async Task SetFieldValue_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PutAsJsonAsync(
            $"/work-items/{Guid.NewGuid()}/fields/{Guid.NewGuid()}",
            new SetWorkItemFieldValueRequest("value", null, null, null, null, null),
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task SetFieldValue_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/work-items/{Guid.NewGuid()}/fields/{Guid.NewGuid()}", ct);
    }
}
