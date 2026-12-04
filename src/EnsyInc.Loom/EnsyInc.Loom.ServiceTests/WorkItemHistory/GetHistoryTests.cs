using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.WorkItems;

namespace EnsyInc.Loom.ServiceTests.WorkItemHistory;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetHistoryTests(ApiFixture fixture) : WorkItemsApiTestBase(fixture)
{
    [Fact]
    public async Task GetHistory_NewItem_HasCreatedRevisionWithInitialValues()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, toDo, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"notes-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var assigneeId = await CreateAnotherUser(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);

        var item = await CreateWorkItem(
            project.Id,
            type.Id,
            "Title",
            description: "Description",
            points: 3.5m,
            parentId: parent.Id,
            assignedToId: assigneeId,
            fieldValues: [new WorkItemFieldValueRequest(field.Id, "Notes", null, null, null, null, null)],
            ct: ct);

        var revision = Assert.Single(await GetHistory(item.Id, ct));
        Assert.Equal(WorkItemRevisionKind.Created, revision.Kind);
        var changes = revision.Changes.ToDictionary(c => c.Property);
        Assert.Equal("Title", changes[WorkItemRevisionProperty.Title].NewValue);
        Assert.Equal("Description", changes[WorkItemRevisionProperty.Description].NewValue);
        Assert.Equal("3.5", changes[WorkItemRevisionProperty.Points].NewValue);
        Assert.Equal(assigneeId, changes[WorkItemRevisionProperty.AssignedTo].NewRefId);
        Assert.Equal("Other User", changes[WorkItemRevisionProperty.AssignedTo].NewValue);
        Assert.Equal(toDo.Id, changes[WorkItemRevisionProperty.Status].NewRefId);
        Assert.Equal(toDo.Name, changes[WorkItemRevisionProperty.Status].NewValue);
        Assert.Equal(parent.Id, changes[WorkItemRevisionProperty.Parent].NewRefId);
        Assert.Equal(parent.Key, changes[WorkItemRevisionProperty.Parent].NewValue);
        Assert.Equal(field.Id, changes[WorkItemRevisionProperty.Field].FieldId);
        Assert.Equal("Notes", changes[WorkItemRevisionProperty.Field].NewValue);
    }

    [Fact]
    public async Task GetHistory_AfterMutation_ChangedByIsTheSignedInUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        await Put($"/work-items/{item.Id}", new UpdateWorkItemRequest("New title", null, null, null), ct);

        var currentUserId = await GetCurrentUserId(ct);
        Assert.All(await GetHistory(item.Id, ct), r => Assert.Equal(currentUserId, r.ChangedById));
    }

    [Fact]
    public async Task GetHistory_AfterUpdate_RecordsOnlyChangedProperties()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Old title", description: "Same", ct: ct);

        await Put($"/work-items/{item.Id}", new UpdateWorkItemRequest("New title", "Same", null, null), ct);

        var revision = (await GetHistory(item.Id, ct))[^1];
        Assert.Equal(WorkItemRevisionKind.Updated, revision.Kind);
        var change = Assert.Single(revision.Changes);
        Assert.Equal(WorkItemRevisionProperty.Title, change.Property);
        Assert.Equal("Old title", change.OldValue);
        Assert.Equal("New title", change.NewValue);
    }

    [Fact]
    public async Task GetHistory_AfterUpdateChangingNothing_RecordsNothing()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", description: "Description", points: 2m, ct: ct);

        await Put($"/work-items/{item.Id}", new UpdateWorkItemRequest("Title", "Description", 2m, null), ct);

        var revision = Assert.Single(await GetHistory(item.Id, ct));
        Assert.Equal(WorkItemRevisionKind.Created, revision.Kind);
    }

    [Fact]
    public async Task GetHistory_AfterTransition_RecordsStatusChange()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, toDo, inProgress) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        await Put($"/work-items/{item.Id}/status", new TransitionWorkItemStatusRequest(inProgress.Id), ct);

        var change = Assert.Single((await GetHistory(item.Id, ct))[^1].Changes);
        Assert.Equal(WorkItemRevisionProperty.Status, change.Property);
        Assert.Equal(toDo.Id, change.OldRefId);
        Assert.Equal(toDo.Name, change.OldValue);
        Assert.Equal(inProgress.Id, change.NewRefId);
        Assert.Equal(inProgress.Name, change.NewValue);
    }

    [Fact]
    public async Task GetHistory_AfterSetParent_RecordsParentChange()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Child", ct: ct);

        await Put($"/work-items/{item.Id}/parent", new SetWorkItemParentRequest(parent.Id), ct);

        var change = Assert.Single((await GetHistory(item.Id, ct))[^1].Changes);
        Assert.Equal(WorkItemRevisionProperty.Parent, change.Property);
        Assert.Null(change.OldRefId);
        Assert.Equal(parent.Id, change.NewRefId);
        Assert.Equal(parent.Key, change.NewValue);
    }

    [Fact]
    public async Task GetHistory_AfterSettingSameParent_RecordsNothing()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Child", parentId: parent.Id, ct: ct);

        await Put($"/work-items/{item.Id}/parent", new SetWorkItemParentRequest(parent.Id), ct);

        Assert.Single(await GetHistory(item.Id, ct));
    }

    [Fact]
    public async Task GetHistory_AfterSettingAndClearingField_RecordsEachChange()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"notes-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest("First", null, null, null, null, null), ct);
        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest("Second", null, null, null, null, null), ct);
        await Delete($"/work-items/{item.Id}/fields/{field.Id}", ct);

        var changes = (await GetHistory(item.Id, ct)).Skip(1).Select(r => Assert.Single(r.Changes)).ToList();
        Assert.Equal(3, changes.Count);
        Assert.All(changes, c => Assert.Equal(field.Id, c.FieldId));
        Assert.Null(changes[0].OldValue);
        Assert.Equal("First", changes[0].NewValue);
        Assert.Equal("First", changes[1].OldValue);
        Assert.Equal("Second", changes[1].NewValue);
        Assert.Equal("Second", changes[2].OldValue);
        Assert.Null(changes[2].NewValue);
    }

    [Fact]
    public async Task GetHistory_AfterChangingDateField_OldValueMatchesPreviousNewValue()
    {
        // The previous value is read back from the db (no DateTimeKind) while the new one comes from
        // the request (Utc); both snapshots of the same date must be formatted identically.
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"due-{Guid.NewGuid()}", WorkItemFieldDataType.Date, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest(null, null, new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc), null, null, null), ct);
        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest(null, null, new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc), null, null, null), ct);

        var changes = (await GetHistory(item.Id, ct)).Skip(1).Select(r => Assert.Single(r.Changes)).ToList();
        Assert.Equal(2, changes.Count);
        Assert.NotNull(changes[0].NewValue);
        Assert.Equal(changes[0].NewValue, changes[1].OldValue);
    }

    [Fact]
    public async Task GetHistory_AfterSettingFieldToSameValue_RecordsNothing()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"notes-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);
        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest("Same", null, null, null, null, null), ct);

        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest("Same", null, null, null, null, null), ct);

        Assert.Equal(2, (await GetHistory(item.Id, ct)).Count);
    }

    [Fact]
    public async Task GetHistory_AfterSettingOptionField_RecordsOptionIdAndLabel()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"high-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        await Put($"/work-items/{item.Id}/fields/{field.Id}", new SetWorkItemFieldValueRequest(null, null, null, null, option.Id, null), ct);

        var change = Assert.Single((await GetHistory(item.Id, ct))[^1].Changes);
        Assert.Equal(option.Id, change.NewRefId);
        Assert.Equal(option.Label, change.NewValue);
    }

    [Fact]
    public async Task GetHistory_AfterAddingAndRemovingMultiOption_RecordsEachOnceAndSkipsReAdd()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var option = await CreateOption(field.Id, $"opt-{Guid.NewGuid()}", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        var optionUrl = $"/work-items/{item.Id}/fields/{field.Id}/options/{option.Id}";
        (await Fixture.Client.PutAsync(optionUrl, null, ct)).EnsureSuccessStatusCode();
        (await Fixture.Client.PutAsync(optionUrl, null, ct)).EnsureSuccessStatusCode();
        await Delete(optionUrl, ct);

        var changes = (await GetHistory(item.Id, ct)).Skip(1).Select(r => Assert.Single(r.Changes)).ToList();
        Assert.Equal(2, changes.Count);
        Assert.Null(changes[0].OldRefId);
        Assert.Equal(option.Id, changes[0].NewRefId);
        Assert.Equal(option.Label, changes[0].NewValue);
        Assert.Equal(option.Id, changes[1].OldRefId);
        Assert.Equal(option.Label, changes[1].OldValue);
        Assert.Null(changes[1].NewRefId);
    }

    [Fact]
    public async Task GetHistory_AfterCreatingAndDeletingLink_RecordsOnBothItemsLabeledFromEachSide()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", $"is blocked by-{Guid.NewGuid()}", ct);
        var source = await CreateWorkItem(project.Id, type.Id, "Source", ct: ct);
        var target = await CreateWorkItem(project.Id, type.Id, "Target", ct: ct);

        var link = await CreateLink(source.Id, relType.Id, target.Id, ct);
        await Delete($"/work-items/{source.Id}/links/{link.Id}", ct);

        var sourceHistory = await GetHistory(source.Id, ct);
        var sourceAdded = Assert.Single(sourceHistory[^2].Changes);
        var sourceRemoved = Assert.Single(sourceHistory[^1].Changes);
        Assert.Equal(relType.Id, sourceAdded.RelationshipTypeId);
        Assert.Equal(target.Id, sourceAdded.NewRefId);
        Assert.Equal($"{relType.Name} {target.Key}", sourceAdded.NewValue);
        Assert.Equal(target.Id, sourceRemoved.OldRefId);
        Assert.Equal($"{relType.Name} {target.Key}", sourceRemoved.OldValue);

        var targetHistory = await GetHistory(target.Id, ct);
        var targetAdded = Assert.Single(targetHistory[^2].Changes);
        var targetRemoved = Assert.Single(targetHistory[^1].Changes);
        Assert.Equal(source.Id, targetAdded.NewRefId);
        Assert.Equal($"{relType.InverseName} {source.Key}", targetAdded.NewValue);
        Assert.Equal(source.Id, targetRemoved.OldRefId);
        Assert.Equal($"{relType.InverseName} {source.Key}", targetRemoved.OldValue);
    }

    [Fact]
    public async Task GetHistory_DeletedItem_EndsWithDeletedRevisionAndStaysReadable()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Title", ct: ct);

        await Delete($"/work-items/{item.Id}", ct);

        var revision = (await GetHistory(item.Id, ct))[^1];
        Assert.Equal(WorkItemRevisionKind.Deleted, revision.Kind);
        Assert.Empty(revision.Changes);
    }

    [Fact]
    public async Task GetHistory_ChildOfDeletedItem_RecordsParentCleared()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var parent = await CreateWorkItem(project.Id, type.Id, "Parent", ct: ct);
        var child = await CreateWorkItem(project.Id, type.Id, "Child", parentId: parent.Id, ct: ct);

        await Delete($"/work-items/{parent.Id}", ct);

        var change = Assert.Single((await GetHistory(child.Id, ct))[^1].Changes);
        Assert.Equal(WorkItemRevisionProperty.Parent, change.Property);
        Assert.Equal(parent.Id, change.OldRefId);
        Assert.Equal(parent.Key, change.OldValue);
        Assert.Null(change.NewRefId);
    }

    [Fact]
    public async Task GetHistory_ItemLinkedToDeletedItem_RecordsLinkRemoved()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var relType = await CreateRelationshipType($"blocks-{Guid.NewGuid()}", $"is blocked by-{Guid.NewGuid()}", ct);
        var source = await CreateWorkItem(project.Id, type.Id, "Source", ct: ct);
        var target = await CreateWorkItem(project.Id, type.Id, "Target", ct: ct);
        await CreateLink(source.Id, relType.Id, target.Id, ct);

        await Delete($"/work-items/{source.Id}", ct);

        var change = Assert.Single((await GetHistory(target.Id, ct))[^1].Changes);
        Assert.Equal(WorkItemRevisionProperty.Link, change.Property);
        Assert.Equal(relType.Id, change.RelationshipTypeId);
        Assert.Equal(source.Id, change.OldRefId);
        Assert.Equal($"{relType.InverseName} {source.Key}", change.OldValue);
    }

    [Fact]
    public async Task GetHistory_UnknownWorkItemId_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.GetAsync($"/work-items/{Guid.NewGuid()}/history", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("WorkItemNotFound", error!.ErrorCode);
    }

    [Fact]
    public async Task GetHistory_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/work-items/{Guid.NewGuid()}/history", ct);
    }

    private async Task Put<T>(string url, T body, CancellationToken ct)
    {
        var response = await Fixture.Client.PutAsJsonAsync(url, body, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task Delete(string url, CancellationToken ct)
    {
        var response = await Fixture.Client.DeleteAsync(url, ct);
        response.EnsureSuccessStatusCode();
    }
}
