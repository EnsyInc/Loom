using System.Net;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Who can read a work item's history: any member of the item's project, also after the item is deleted; to
/// anyone else the item doesn't exist.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class HistoryPermissionTests(ApiFixture fixture) : PermissionsApiTestBase(fixture)
{
    [Fact]
    public async Task GetHistory_ByRole_VisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        var url = $"/work-items/{s.Item.Id}/history";

        await AssertError(await Send(HttpMethod.Get, url, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        var history = await ReadAs<GetWorkItemHistoryResponse>(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), ct);
        Assert.Equal([WorkItemRevisionKind.Created], history.Revisions.Select(r => r.Kind));
    }

    [Fact]
    public async Task GetHistory_DeletedItem_StillVisibleToMembersOnly()
    {
        var ct = TestContext.Current.CancellationToken;
        var s = await CreateScenario(ct);
        await AssertStatus(await Send(HttpMethod.Delete, $"/work-items/{s.Item.Id}", null, s.Contributor.Token, ct), HttpStatusCode.NoContent, ct);
        var url = $"/work-items/{s.Item.Id}/history";

        await AssertError(await Send(HttpMethod.Get, url, null, s.Outsider.Token, ct), HttpStatusCode.NotFound, "WorkItemNotFound", ct);
        var history = await ReadAs<GetWorkItemHistoryResponse>(await Send(HttpMethod.Get, url, null, s.Viewer.Token, ct), ct);
        Assert.Equal([WorkItemRevisionKind.Created, WorkItemRevisionKind.Deleted], history.Revisions.Select(r => r.Kind));
    }
}
