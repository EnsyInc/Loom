using System.Net;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Who can read and change a work item's field values: any member of the item's project can read them,
/// Contributors and Admins can change them, and to anyone else the item doesn't exist.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class FieldValuesPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task ListFieldValues_ByRole_VisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/work-items/{s.Item.Id}/fields";

        await AssertError(await Send(HttpMethod.Get, url, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        await AssertStatus(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), HttpStatusCode.OK, ct);
    }

    [Fact]
    public async Task SetAndClearFieldValue_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var field = await CreateField(s.Type.Id, $"notes{Guid.NewGuid():N}", WorkItemFieldDataType.Text, required: false, null, ct);
        var url = $"/work-items/{s.Item.Id}/fields/{field.Id}";
        var value = new SetWorkItemFieldValueRequest("Some notes", null, null, null, null, null);

        await AssertError(await Send(HttpMethod.Put, url, value, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Put, url, value, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Put, url, value, s.Contributor.Token, ct), HttpStatusCode.OK, ct);

        // Not visible is not found, and clearing a value on an item that isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        var stillSet = await ReadAs<GetWorkItemFieldValuesResponse>(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}/fields", null, s.Viewer.Token, ct), ct);
        Assert.Single(stillSet.FieldValues, v => v.FieldId == field.Id);
        await AssertForbidden(await Send(HttpMethod.Delete, url, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
    }

    [Fact]
    public async Task AddAndRemoveMultiOptionValue_ByRole_ContributorsOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var field = await CreateField(s.Type.Id, $"labels{Guid.NewGuid():N}", WorkItemFieldDataType.MultiOption, required: false, null, ct);
        var option = await CreateOption(field.Id, $"Option-{Guid.NewGuid()}", 1, ct);
        var url = $"/work-items/{s.Item.Id}/fields/{field.Id}/options/{option.Id}";

        await AssertError(await Send(HttpMethod.Put, url, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        await AssertForbidden(await Send(HttpMethod.Put, url, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Put, url, null, s.Contributor.Token, ct), HttpStatusCode.OK, ct);

        // Not visible is not found, and deselecting from an item that isn't there succeeds without doing anything.
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Outsider.Token, ct), HttpStatusCode.NoContent, ct);
        var stillSelected = await ReadAs<GetWorkItemFieldValuesResponse>(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}/fields", null, s.Viewer.Token, ct), ct);
        Assert.Single(stillSelected.FieldValues);
        await AssertForbidden(await Send(HttpMethod.Delete, url, null, s.Viewer.Token, ct), ct);
        await AssertStatus(await Send(HttpMethod.Delete, url, null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);

        var values = await ReadAs<GetWorkItemFieldValuesResponse>(await Send(HttpMethod.Get, $"/work-items/{s.Item.Id}/fields", null, s.Viewer.Token, ct), ct);
        Assert.Empty(values.FieldValues);
    }
}
