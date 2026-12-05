using System.Net;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.SavedQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetSavedQueryResultsTests(ApiFixture fixture) : SavedQueriesApiTestBase(fixture)
{
    [Fact]
    public async Task Results_RunsFilterAndSortWithPagingAndTotal()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var a = await CreateWorkItem(project.Id, type.Id, "A", ct: ct);
        var b = await CreateWorkItem(project.Id, type.Id, "B", ct: ct);
        var c = await CreateWorkItem(project.Id, type.Id, "C", ct: ct);
        var saved = await CreateSavedQuery(
            new SaveQueryRequest(UniqueName(), null, IsShared: false, new WorkItemFilterRequest(ProjectIds: [project.Id]), new WorkItemSortRequest(WorkItemSortBy.Title, Direction: SortDirection.Desc)),
            ct);

        var all = await Results(saved.Id, ct);
        var page = await Results(saved.Id, ct, offset: 1, limit: 1);

        Assert.Equal([c.Id, b.Id, a.Id], all.Items.Select(i => i.Id));
        Assert.Equal(3, all.Total);
        Assert.Empty(all.Warnings);
        Assert.Equal([b.Id], page.Items.Select(i => i.Id));
        Assert.Equal(3, page.Total);
        Assert.Equal(1, page.Offset);
        Assert.Equal(1, page.Limit);
    }

    [Fact]
    public async Task Results_QueryTiedToProject_OnlyMatchesThatProject()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var inA = await CreateWorkItem(projectA.Id, typeA.Id, "In A", ct: ct);
        await CreateWorkItem(projectB.Id, typeB.Id, "In B", ct: ct);
        var saved = await CreateSavedQuery(
            new SaveQueryRequest(UniqueName(), projectA.Id, IsShared: false, new WorkItemFilterRequest(ProjectIds: [projectA.Id, projectB.Id])),
            ct);

        var body = await Results(saved.Id, ct);

        Assert.Equal([inA.Id], body.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Results_SharedQueryWithMe_RunsAsTheCaller()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var me = await GetCurrentUserId(ct);
        var other = await CreateOtherUser(ct);
        // The other user isn't a site admin, so needs to see the project to tie their query to it.
        (await Send(HttpMethod.Put, $"/projects/{project.Id}/members/{other.Id}", new SetProjectMemberRequest(ProjectRole.Viewer), null, ct)).EnsureSuccessStatusCode();
        var mine = await CreateWorkItem(project.Id, type.Id, "Mine", assignedToId: me, ct: ct);
        var theirs = await CreateWorkItem(project.Id, type.Id, "Theirs", assignedToId: other.Id, ct: ct);
        var saved = await CreateSavedQuery(
            new SaveQueryRequest(UniqueName(), project.Id, IsShared: true, new WorkItemFilterRequest(Assignee: new AssigneeFilterRequest(Me: true))),
            ct,
            other.Token);

        var asMe = await Results(saved.Id, ct);
        var asOwner = await Results(saved.Id, ct, other.Token);

        Assert.Equal([mine.Id], asMe.Items.Select(i => i.Id));
        Assert.Equal([theirs.Id], asOwner.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Results_ConditionFieldDeleted_MatchesNothingWithWarning()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"text-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Item", ct: ct);
        await SetFieldValue(item.Id, field.Id, TextValue("hello"), ct);
        var saved = await CreateSavedQuery(
            new SaveQueryRequest(UniqueName(), project.Id, IsShared: false, new WorkItemFilterRequest(Fields: [new FieldConditionRequest(field.Id, FieldConditionOp.Equals, ["hello"])])),
            ct);
        var before = await Results(saved.Id, ct);

        (await Fixture.Client.DeleteAsync($"/work-item-types/{type.Id}/fields/{field.Id}", ct)).EnsureSuccessStatusCode();
        var after = await Results(saved.Id, ct);

        Assert.Equal([item.Id], before.Items.Select(i => i.Id));
        Assert.Empty(before.Warnings);
        Assert.Empty(after.Items);
        Assert.Equal(0, after.Total);
        var warning = Assert.Single(after.Warnings);
        Assert.StartsWith("Filter.Fields[0]", warning);
    }

    [Fact]
    public async Task Results_ConditionOptionDeleted_MatchesNothingWithWarning()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var high = await CreateOption(field.Id, "High", 2, ct);
        var low = await CreateOption(field.Id, "Low", 1, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Item", ct: ct);
        await SetFieldValue(item.Id, field.Id, OptionValue(low.Id), ct);
        var saved = await CreateSavedQuery(
            new SaveQueryRequest(
                UniqueName(),
                project.Id,
                IsShared: false,
                new WorkItemFilterRequest(Fields: [new FieldConditionRequest(field.Id, FieldConditionOp.AnyOf, [low.Id.ToString(), high.Id.ToString()])])),
            ct);

        (await Fixture.Client.DeleteAsync($"/fields/{field.Id}/options/{high.Id}", ct)).EnsureSuccessStatusCode();
        var after = await Results(saved.Id, ct);

        Assert.Empty(after.Items);
        var warning = Assert.Single(after.Warnings);
        Assert.StartsWith("Filter.Fields[0]", warning);
    }

    [Fact]
    public async Task Results_SortFieldDeleted_FallsBackToDefaultOrderWithWarning()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"text-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var item = await CreateWorkItem(project.Id, type.Id, "Item", ct: ct);
        var saved = await CreateSavedQuery(
            new SaveQueryRequest(UniqueName(), project.Id, IsShared: false, null, new WorkItemSortRequest(WorkItemSortBy.Field, field.Id)),
            ct);

        (await Fixture.Client.DeleteAsync($"/work-item-types/{type.Id}/fields/{field.Id}", ct)).EnsureSuccessStatusCode();
        var after = await Results(saved.Id, ct);

        Assert.Equal([item.Id], after.Items.Select(i => i.Id));
        var warning = Assert.Single(after.Warnings);
        Assert.StartsWith("Sort", warning);
    }

    [Fact]
    public async Task Results_AnotherUsersPrivateQuery_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var other = await CreateOtherUser(ct);
        var saved = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct, other.Token);

        var response = await GetResults(saved.Id, ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task Results_NonExistent_Returns404()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await GetResults(Guid.NewGuid(), ct);

        await AssertError(response, HttpStatusCode.NotFound, "SavedQueryNotFound", ct);
    }

    [Fact]
    public async Task Results_InvalidPaging_Returns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var saved = await CreateSavedQuery(new SaveQueryRequest(UniqueName(), null, IsShared: false, null), ct);

        var negativeOffset = await GetResults(saved.Id, ct, offset: -1);
        var tooBig = await GetResults(saved.Id, ct, limit: 201);

        await AssertValidationError(negativeOffset, "offset", ct);
        await AssertValidationError(tooBig, "limit", ct);
    }
}
