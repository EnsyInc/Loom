using System.Net;
using System.Net.Http.Json;
using System.Text;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.WorkItemQueries;

[Collection(ApiCollectionDefinition.Name)]
public sealed class QueryWorkItemsTests(ApiFixture fixture) : WorkItemQueriesApiTestBase(fixture)
{
    #region Built-in parts

    [Fact]
    public async Task Query_ProjectOnly_ReturnsAllItsItemsWithTotalAndDefaultPaging()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var first = await CreateWorkItem(project.Id, type.Id, "First", ct: ct);
        var second = await CreateWorkItem(project.Id, type.Id, "Second", ct: ct);

        var body = await Query(new WorkItemFilterRequest(ProjectIds: [project.Id]), ct);

        Assert.Equal([first.Id, second.Id], body.Items.Select(i => i.Id));
        Assert.Equal(2, body.Total);
        Assert.Equal(0, body.Offset);
        Assert.Equal(50, body.Limit);
        Assert.Empty(body.Warnings);
        Assert.Equal(first.Key, body.Items.First().Key);
    }

    [Fact]
    public async Task Query_NoFilter_MatchesItemsOfEveryProject()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        await CreateWorkItem(projectA.Id, typeA.Id, "In A", ct: ct);
        await CreateWorkItem(projectB.Id, typeB.Id, "In B", ct: ct);

        var body = await Query(null, ct);

        Assert.True(body.Total >= 2);
    }

    [Fact]
    public async Task Query_SeveralProjects_MatchesItemsOfAnyOfThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var (projectC, typeC, _, _) = await CreateReadyProjectAndType(ct);
        var inA = await CreateWorkItem(projectA.Id, typeA.Id, "In A", ct: ct);
        var inB = await CreateWorkItem(projectB.Id, typeB.Id, "In B", ct: ct);
        await CreateWorkItem(projectC.Id, typeC.Id, "In C", ct: ct);

        var ids = await QueryIds(new WorkItemFilterRequest(ProjectIds: [projectA.Id, projectB.Id]), ct);

        Assert.Equal(new[] { inA.Id, inB.Id }.Order(), ids.Order());
    }

    [Fact]
    public async Task Query_TypeStatusAndParent_MatchOnlyThoseItems()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, typeA, _, inProgress) = await CreateReadyProjectAndType(ct);
        var typeB = await CreateSecondType(project.Id, ct);
        var parent = await CreateWorkItem(project.Id, typeA.Id, "Parent", ct: ct);
        var child = await CreateWorkItem(project.Id, typeA.Id, "Child", parentId: parent.Id, ct: ct);
        var started = await CreateWorkItem(project.Id, typeA.Id, "Started", ct: ct);
        await TransitionStatus(started.Id, inProgress.Id, ct);
        var ofTypeB = await CreateWorkItem(project.Id, typeB.Id, "Type B", ct: ct);

        var byType = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], TypeIds: [typeB.Id]), ct);
        var byStatus = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], StatusIds: [inProgress.Id]), ct);
        var byParent = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], ParentIds: [parent.Id]), ct);

        Assert.Equal([ofTypeB.Id], byType);
        Assert.Equal([started.Id], byStatus);
        Assert.Equal([child.Id], byParent);
    }

    [Fact]
    public async Task Query_StatusCategories_MatchesItemsInAnyOfThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, done) = await CreateReadyProjectAndTypeWithDone(ct);
        var toDoItem = await CreateWorkItem(project.Id, type.Id, "To do", ct: ct);
        var doneItem = await CreateWorkItem(project.Id, type.Id, "Done", ct: ct);
        await TransitionStatus(doneItem.Id, done.Id, ct);

        var onlyDone = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], StatusCategories: [StatusCategory.Done]), ct);
        var toDoOrDone = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], StatusCategories: [StatusCategory.ToDo, StatusCategory.Done]), ct);

        Assert.Equal([doneItem.Id], onlyDone);
        Assert.Equal([toDoItem.Id, doneItem.Id], toDoOrDone);
    }

    [Fact]
    public async Task Query_AssigneeMeOrUnassigned_MatchesTheCallersAndUnassignedItems()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var me = await GetCurrentUserId(ct);
        var other = await CreateAnotherUser(ct);
        var mine = await CreateWorkItem(project.Id, type.Id, "Mine", assignedToId: me, ct: ct);
        await CreateWorkItem(project.Id, type.Id, "Theirs", assignedToId: other, ct: ct);
        var unassigned = await CreateWorkItem(project.Id, type.Id, "Nobody's", ct: ct);

        var ids = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], Assignee: new AssigneeFilterRequest(Me: true, Unassigned: true)), ct);

        Assert.Equal([mine.Id, unassigned.Id], ids);
    }

    [Fact]
    public async Task Query_AssigneeUserIds_MatchesItemsAssignedToThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var me = await GetCurrentUserId(ct);
        var other = await CreateAnotherUser(ct);
        await CreateWorkItem(project.Id, type.Id, "Mine", assignedToId: me, ct: ct);
        var theirs = await CreateWorkItem(project.Id, type.Id, "Theirs", assignedToId: other, ct: ct);
        await CreateWorkItem(project.Id, type.Id, "Nobody's", ct: ct);

        var ids = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id], Assignee: new AssigneeFilterRequest(UserIds: [other])), ct);

        Assert.Equal([theirs.Id], ids);
    }

    [Fact]
    public async Task Query_SeveralParts_AllMustMatch()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, inProgress) = await CreateReadyProjectAndType(ct);
        var me = await GetCurrentUserId(ct);
        var other = await CreateAnotherUser(ct);
        var mineToDo = await CreateWorkItem(project.Id, type.Id, "Mine, to do", assignedToId: me, ct: ct);
        var mineStarted = await CreateWorkItem(project.Id, type.Id, "Mine, started", assignedToId: me, ct: ct);
        await TransitionStatus(mineStarted.Id, inProgress.Id, ct);
        await CreateWorkItem(project.Id, type.Id, "Theirs, to do", assignedToId: other, ct: ct);

        var ids = await QueryIds(
            new WorkItemFilterRequest(ProjectIds: [project.Id], StatusCategories: [StatusCategory.ToDo], Assignee: new AssigneeFilterRequest(Me: true)),
            ct);

        Assert.Equal([mineToDo.Id], ids);
    }

    [Fact]
    public async Task Query_SprintActiveOrBacklog_MatchesItemsInTheirProjectsActiveSprintOrInNone()
    {
        var ct = TestContext.Current.CancellationToken;
        var (projectA, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var (projectB, typeB, _, _) = await CreateReadyProjectAndType(ct);
        var activeA = await CreateSprint(projectA.Id, ct: ct);
        await StartSprint(activeA.Id, ct);
        var plannedA = await CreateSprint(projectA.Id, ct: ct);
        var activeB = await CreateSprint(projectB.Id, ct: ct);
        await StartSprint(activeB.Id, ct);

        var inActiveA = await CreateWorkItem(projectA.Id, typeA.Id, "In A's active sprint", ct: ct);
        await MoveToSprint(inActiveA.Id, activeA.Id, ct);
        var inPlannedA = await CreateWorkItem(projectA.Id, typeA.Id, "In A's planned sprint", ct: ct);
        await MoveToSprint(inPlannedA.Id, plannedA.Id, ct);
        var inBacklogA = await CreateWorkItem(projectA.Id, typeA.Id, "In A's backlog", ct: ct);
        var inActiveB = await CreateWorkItem(projectB.Id, typeB.Id, "In B's active sprint", ct: ct);
        await MoveToSprint(inActiveB.Id, activeB.Id, ct);

        var projects = new[] { projectA.Id, projectB.Id };
        var active = await QueryIds(new WorkItemFilterRequest(ProjectIds: projects, Sprint: new SprintFilterRequest(Active: true)), ct);
        var activeOrBacklog = await QueryIds(new WorkItemFilterRequest(ProjectIds: projects, Sprint: new SprintFilterRequest(Active: true, Backlog: true)), ct);
        var bySprintId = await QueryIds(new WorkItemFilterRequest(ProjectIds: projects, Sprint: new SprintFilterRequest(SprintIds: [plannedA.Id])), ct);

        Assert.Equal(new[] { inActiveA.Id, inActiveB.Id }.Order(), active.Order());
        Assert.Equal(new[] { inActiveA.Id, inBacklogA.Id, inActiveB.Id }.Order(), activeOrBacklog.Order());
        Assert.Equal([inPlannedA.Id], bySprintId);
    }

    #endregion

    #region Field conditions

    [Fact]
    public async Task Query_TextField_EqualsAndContains()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"text-{Guid.NewGuid()}", WorkItemFieldDataType.Text, required: false, defaultValue: null, ct);
        var alpha = await CreateWorkItem(project.Id, type.Id, "Alpha", ct: ct);
        await SetFieldValue(alpha.Id, field.Id, TextValue("Alpha beta"), ct);
        var gamma = await CreateWorkItem(project.Id, type.Id, "Gamma", ct: ct);
        await SetFieldValue(gamma.Id, field.Id, TextValue("Gamma"), ct);
        await CreateWorkItem(project.Id, type.Id, "No value", ct: ct);

        var equals = await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Equals, "Gamma"), ct);
        var contains = await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Contains, "beta"), ct);

        Assert.Equal([gamma.Id], equals);
        Assert.Equal([alpha.Id], contains);
    }

    [Fact]
    public async Task Query_NumberField_ComparisonsAndBetween()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"number-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);
        var one = await CreateWorkItem(project.Id, type.Id, "One", ct: ct);
        await SetFieldValue(one.Id, field.Id, NumberValue(1m), ct);
        var five = await CreateWorkItem(project.Id, type.Id, "Five", ct: ct);
        await SetFieldValue(five.Id, field.Id, NumberValue(5m), ct);
        var ten = await CreateWorkItem(project.Id, type.Id, "Ten", ct: ct);
        await SetFieldValue(ten.Id, field.Id, NumberValue(10.5m), ct);
        await CreateWorkItem(project.Id, type.Id, "No value", ct: ct);

        Assert.Equal([five.Id, ten.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Gte, "5"), ct));
        Assert.Equal([ten.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Gt, "5"), ct));
        Assert.Equal([one.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Lt, "5"), ct));
        Assert.Equal([one.Id, five.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Lte, "5"), ct));
        Assert.Equal([ten.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Equals, "10.5"), ct));
        Assert.Equal([five.Id, ten.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Between, "5", "10.5"), ct));
    }

    [Fact]
    public async Task Query_DateField_ComparisonsAndBetween()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"date-{Guid.NewGuid()}", WorkItemFieldDataType.Date, required: false, defaultValue: null, ct);
        var january = await CreateWorkItem(project.Id, type.Id, "January", ct: ct);
        await SetFieldValue(january.Id, field.Id, DateValue(new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc)), ct);
        var february = await CreateWorkItem(project.Id, type.Id, "February", ct: ct);
        await SetFieldValue(february.Id, field.Id, DateValue(new DateTime(2026, 2, 10, 0, 0, 0, DateTimeKind.Utc)), ct);
        var march = await CreateWorkItem(project.Id, type.Id, "March", ct: ct);
        await SetFieldValue(march.Id, field.Id, DateValue(new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc)), ct);

        Assert.Equal([february.Id, march.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Between, "2026-01-15", "2026-03-10"), ct));
        Assert.Equal([march.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Gt, "2026-02-10"), ct));
        Assert.Equal([january.Id, february.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Lte, "2026-02-10T00:00:00Z"), ct));
        Assert.Equal([february.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Equals, "2026-02-10"), ct));
    }

    [Fact]
    public async Task Query_BoolField_Equals()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"bool-{Guid.NewGuid()}", WorkItemFieldDataType.Bool, required: false, defaultValue: null, ct);
        var yes = await CreateWorkItem(project.Id, type.Id, "Yes", ct: ct);
        await SetFieldValue(yes.Id, field.Id, BoolValue(true), ct);
        var no = await CreateWorkItem(project.Id, type.Id, "No", ct: ct);
        await SetFieldValue(no.Id, field.Id, BoolValue(false), ct);
        await CreateWorkItem(project.Id, type.Id, "No value", ct: ct);

        Assert.Equal([yes.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Equals, "true"), ct));
        Assert.Equal([no.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Equals, "false"), ct));
    }

    [Fact]
    public async Task Query_OptionField_AnyOfAndRankComparisons()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var high = await CreateOption(field.Id, "High", 3, ct);
        var low = await CreateOption(field.Id, "Low", 1, ct);
        var medium = await CreateOption(field.Id, "Medium", 2, ct);
        var lowItem = await CreateWorkItem(project.Id, type.Id, "Low", ct: ct);
        await SetFieldValue(lowItem.Id, field.Id, OptionValue(low.Id), ct);
        var mediumItem = await CreateWorkItem(project.Id, type.Id, "Medium", ct: ct);
        await SetFieldValue(mediumItem.Id, field.Id, OptionValue(medium.Id), ct);
        var highItem = await CreateWorkItem(project.Id, type.Id, "High", ct: ct);
        await SetFieldValue(highItem.Id, field.Id, OptionValue(high.Id), ct);
        await CreateWorkItem(project.Id, type.Id, "No value", ct: ct);

        Assert.Equal([lowItem.Id, highItem.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.AnyOf, low.Id.ToString(), high.Id.ToString()), ct));
        Assert.Equal([mediumItem.Id, highItem.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Gte, medium.Id.ToString()), ct));
        Assert.Equal([lowItem.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.Lt, medium.Id.ToString()), ct));
    }

    [Fact]
    public async Task Query_MultiOptionField_AnyOfAndAllOf()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);
        var a = await CreateOption(field.Id, "A", 1, ct);
        var b = await CreateOption(field.Id, "B", 2, ct);
        var c = await CreateOption(field.Id, "C", 3, ct);
        var withAB = await CreateWorkItem(project.Id, type.Id, "A and B", ct: ct);
        await AddMultiOptionValue(withAB.Id, field.Id, a.Id, ct);
        await AddMultiOptionValue(withAB.Id, field.Id, b.Id, ct);
        var withA = await CreateWorkItem(project.Id, type.Id, "A only", ct: ct);
        await AddMultiOptionValue(withA.Id, field.Id, a.Id, ct);
        var withC = await CreateWorkItem(project.Id, type.Id, "C only", ct: ct);
        await AddMultiOptionValue(withC.Id, field.Id, c.Id, ct);

        Assert.Equal([withAB.Id, withC.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.AnyOf, b.Id.ToString(), c.Id.ToString()), ct));
        Assert.Equal([withAB.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.AllOf, a.Id.ToString(), b.Id.ToString()), ct));
    }

    [Fact]
    public async Task Query_UserField_AnyOfWithMeAndUserId()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"reviewer-{Guid.NewGuid()}", WorkItemFieldDataType.User, required: false, defaultValue: null, ct);
        var me = await GetCurrentUserId(ct);
        var other = await CreateAnotherUser(ct);
        var mine = await CreateWorkItem(project.Id, type.Id, "Reviewed by me", ct: ct);
        await SetFieldValue(mine.Id, field.Id, UserValue(me), ct);
        var theirs = await CreateWorkItem(project.Id, type.Id, "Reviewed by them", ct: ct);
        await SetFieldValue(theirs.Id, field.Id, UserValue(other), ct);
        await CreateWorkItem(project.Id, type.Id, "No reviewer", ct: ct);

        Assert.Equal([mine.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.AnyOf, "me"), ct));
        Assert.Equal([mine.Id, theirs.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.AnyOf, "me", other.ToString()), ct));
    }

    [Fact]
    public async Task Query_IsEmpty_MatchesOnlyItemsOfTheFieldsTypeWithoutAValue()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, typeA, _, _) = await CreateReadyProjectAndType(ct);
        var typeB = await CreateSecondType(project.Id, ct);
        var field = await CreateField(typeA.Id, $"estimate-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);
        var withValue = await CreateWorkItem(project.Id, typeA.Id, "With value", ct: ct);
        await SetFieldValue(withValue.Id, field.Id, NumberValue(3m), ct);
        var withoutValue = await CreateWorkItem(project.Id, typeA.Id, "Without value", ct: ct);
        await CreateWorkItem(project.Id, typeB.Id, "Type without the field", ct: ct);

        Assert.Equal([withoutValue.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.IsEmpty), ct));
        Assert.Equal([withValue.Id], await QueryIds(ForField(project.Id, field.Id, FieldConditionOp.IsNotEmpty), ct));
    }

    [Fact]
    public async Task Query_SeveralFieldConditions_AllMustMatch()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var number = await CreateField(type.Id, $"number-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);
        var flag = await CreateField(type.Id, $"flag-{Guid.NewGuid()}", WorkItemFieldDataType.Bool, required: false, defaultValue: null, ct);
        var both = await CreateWorkItem(project.Id, type.Id, "Both", ct: ct);
        await SetFieldValue(both.Id, number.Id, NumberValue(7m), ct);
        await SetFieldValue(both.Id, flag.Id, BoolValue(true), ct);
        var numberOnly = await CreateWorkItem(project.Id, type.Id, "Number only", ct: ct);
        await SetFieldValue(numberOnly.Id, number.Id, NumberValue(7m), ct);

        var ids = await QueryIds(
            new WorkItemFilterRequest(
                ProjectIds: [project.Id],
                Fields: [new FieldConditionRequest(number.Id, FieldConditionOp.Gt, ["5"]), new FieldConditionRequest(flag.Id, FieldConditionOp.Equals, ["true"])]),
            ct);

        Assert.Equal([both.Id], ids);
    }

    #endregion

    #region Sort and paging

    [Fact]
    public async Task Query_DefaultOrder_IsByStatusCategoryThenProjectKeyAndNumber()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, inProgress) = await CreateReadyProjectAndType(ct);
        var first = await CreateWorkItem(project.Id, type.Id, "First", ct: ct);
        var second = await CreateWorkItem(project.Id, type.Id, "Second", ct: ct);
        await TransitionStatus(first.Id, inProgress.Id, ct);
        var third = await CreateWorkItem(project.Id, type.Id, "Third", ct: ct);

        var ids = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id]), ct);

        Assert.Equal([second.Id, third.Id, first.Id], ids);
    }

    [Fact]
    public async Task Query_SortByFieldOption_UsesRankWithEmptyValuesLastInBothDirections()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var high = await CreateOption(field.Id, "High", 3, ct);
        var low = await CreateOption(field.Id, "Low", 1, ct);
        var medium = await CreateOption(field.Id, "Medium", 2, ct);
        var highItem = await CreateWorkItem(project.Id, type.Id, "High", ct: ct);
        await SetFieldValue(highItem.Id, field.Id, OptionValue(high.Id), ct);
        var noValue = await CreateWorkItem(project.Id, type.Id, "No value", ct: ct);
        var lowItem = await CreateWorkItem(project.Id, type.Id, "Low", ct: ct);
        await SetFieldValue(lowItem.Id, field.Id, OptionValue(low.Id), ct);
        var mediumItem = await CreateWorkItem(project.Id, type.Id, "Medium", ct: ct);
        await SetFieldValue(mediumItem.Id, field.Id, OptionValue(medium.Id), ct);
        var filter = new WorkItemFilterRequest(ProjectIds: [project.Id]);

        var ascending = await QueryIds(filter, ct, new WorkItemSortRequest(WorkItemSortBy.Field, field.Id));
        var descending = await QueryIds(filter, ct, new WorkItemSortRequest(WorkItemSortBy.Field, field.Id, SortDirection.Desc));

        Assert.Equal([lowItem.Id, mediumItem.Id, highItem.Id, noValue.Id], ascending);
        Assert.Equal([highItem.Id, mediumItem.Id, lowItem.Id, noValue.Id], descending);
    }

    [Fact]
    public async Task Query_SortByPointsDesc_PutsItemsWithoutPointsLast()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var three = await CreateWorkItem(project.Id, type.Id, "Three", points: 3m, ct: ct);
        var none = await CreateWorkItem(project.Id, type.Id, "None", ct: ct);
        var eight = await CreateWorkItem(project.Id, type.Id, "Eight", points: 8m, ct: ct);

        var ids = await QueryIds(new WorkItemFilterRequest(ProjectIds: [project.Id]), ct, new WorkItemSortRequest(WorkItemSortBy.Points, Direction: SortDirection.Desc));

        Assert.Equal([eight.Id, three.Id, none.Id], ids);
    }

    [Fact]
    public async Task Query_SortByTitleAndNumber_OrdersByThem()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var bravo = await CreateWorkItem(project.Id, type.Id, "Bravo", ct: ct);
        var alpha = await CreateWorkItem(project.Id, type.Id, "Alpha", ct: ct);
        var charlie = await CreateWorkItem(project.Id, type.Id, "Charlie", ct: ct);
        var filter = new WorkItemFilterRequest(ProjectIds: [project.Id]);

        var byTitle = await QueryIds(filter, ct, new WorkItemSortRequest(WorkItemSortBy.Title));
        var byNumberDesc = await QueryIds(filter, ct, new WorkItemSortRequest(WorkItemSortBy.Number, Direction: SortDirection.Desc));

        Assert.Equal([alpha.Id, bravo.Id, charlie.Id], byTitle);
        Assert.Equal([charlie.Id, alpha.Id, bravo.Id], byNumberDesc);
    }

    [Fact]
    public async Task Query_OffsetAndLimit_ReturnThatSliceAndTheTotal()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, type, _, _) = await CreateReadyProjectAndType(ct);
        var items = new List<GetWorkItemResponse>();
        for (var i = 0; i < 5; i++)
        {
            items.Add(await CreateWorkItem(project.Id, type.Id, $"Item {i}", ct: ct));
        }

        var body = await Query(new WorkItemFilterRequest(ProjectIds: [project.Id]), ct, new WorkItemSortRequest(WorkItemSortBy.Number), offset: 1, limit: 2);

        Assert.Equal([items[1].Id, items[2].Id], body.Items.Select(i => i.Id));
        Assert.Equal(5, body.Total);
        Assert.Equal(1, body.Offset);
        Assert.Equal(2, body.Limit);
    }

    #endregion

    #region Validation

    [Fact]
    public async Task Query_EmptyList_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await PostQuery(new QueryWorkItemsRequest(new WorkItemFilterRequest(ProjectIds: [])), ct);

        await AssertValidationError(response, "Filter.ProjectIds", ct);
    }

    [Fact]
    public async Task Query_AssigneeOrSprintWithNothingSet_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;

        var assignee = await PostQuery(new QueryWorkItemsRequest(new WorkItemFilterRequest(Assignee: new AssigneeFilterRequest(Me: false))), ct);
        var sprint = await PostQuery(new QueryWorkItemsRequest(new WorkItemFilterRequest(Sprint: new SprintFilterRequest())), ct);

        await AssertValidationError(assignee, "Filter.Assignee", ct);
        await AssertValidationError(sprint, "Filter.Sprint", ct);
    }

    [Fact]
    public async Task Query_MoreThan20FieldConditions_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var conditions = Enumerable.Range(0, 21).Select(_ => new FieldConditionRequest(Guid.NewGuid(), FieldConditionOp.IsNotEmpty)).ToList();

        var response = await PostQuery(new QueryWorkItemsRequest(new WorkItemFilterRequest(Fields: conditions)), ct);

        await AssertValidationError(response, "Filter.Fields", ct);
    }

    [Fact]
    public async Task Query_SortFieldIdMissingOrMisplaced_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;

        var missing = await PostQuery(new QueryWorkItemsRequest(null, new WorkItemSortRequest(WorkItemSortBy.Field)), ct);
        var misplaced = await PostQuery(new QueryWorkItemsRequest(null, new WorkItemSortRequest(WorkItemSortBy.Title, Guid.NewGuid())), ct);

        await AssertValidationError(missing, "Sort.FieldId", ct);
        await AssertValidationError(misplaced, "Sort.FieldId", ct);
    }

    [Fact]
    public async Task Query_UnknownField_ReturnsValidationErrorOnTheCondition()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await PostQuery(new QueryWorkItemsRequest(new WorkItemFilterRequest(Fields: [new FieldConditionRequest(Guid.NewGuid(), FieldConditionOp.IsEmpty)])), ct);

        await AssertValidationError(response, "Filter.Fields[0].FieldId", ct);
    }

    [Fact]
    public async Task Query_OperatorNotAllowedForDataType_ReturnsValidationErrorOnTheOp()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"number-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);

        var response = await PostQuery(new QueryWorkItemsRequest(ForField(null, field.Id, FieldConditionOp.Contains, "5")), ct);

        await AssertValidationError(response, "Filter.Fields[0].Op", ct);
    }

    [Fact]
    public async Task Query_BadValues_ReturnsValidationErrorForEachCondition()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);
        var number = await CreateField(type.Id, $"number-{Guid.NewGuid()}", WorkItemFieldDataType.Number, required: false, defaultValue: null, ct);
        var date = await CreateField(type.Id, $"date-{Guid.NewGuid()}", WorkItemFieldDataType.Date, required: false, defaultValue: null, ct);

        var response = await PostQuery(
            new QueryWorkItemsRequest(new WorkItemFilterRequest(Fields:
            [
                new FieldConditionRequest(number.Id, FieldConditionOp.Between, ["1"]),
                new FieldConditionRequest(number.Id, FieldConditionOp.Gt, ["five"]),
                new FieldConditionRequest(date.Id, FieldConditionOp.Equals, ["15/01/2026"]),
                new FieldConditionRequest(number.Id, FieldConditionOp.Between, ["10", "1"]),
                new FieldConditionRequest(number.Id, FieldConditionOp.IsEmpty, ["1"]),
            ])),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Equal(
            ["Filter.Fields[0].Values", "Filter.Fields[1].Values", "Filter.Fields[2].Values", "Filter.Fields[3].Values", "Filter.Fields[4].Values"],
            error.Parameters.Keys.Order());
    }

    [Fact]
    public async Task Query_OptionOfAnotherField_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"priority-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var otherField = await CreateField(type.Id, $"severity-{Guid.NewGuid()}", WorkItemFieldDataType.Option, required: false, defaultValue: null, ct);
        var otherOption = await CreateOption(otherField.Id, "Major", 1, ct);

        var response = await PostQuery(new QueryWorkItemsRequest(ForField(null, field.Id, FieldConditionOp.AnyOf, otherOption.Id.ToString())), ct);

        await AssertValidationError(response, "Filter.Fields[0].Values", ct);
    }

    [Fact]
    public async Task Query_UserThatDoesNotExist_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"reviewer-{Guid.NewGuid()}", WorkItemFieldDataType.User, required: false, defaultValue: null, ct);

        var response = await PostQuery(new QueryWorkItemsRequest(ForField(null, field.Id, FieldConditionOp.AnyOf, "me", Guid.NewGuid().ToString())), ct);

        await AssertValidationError(response, "Filter.Fields[0].Values", ct);
    }

    [Fact]
    public async Task Query_SortByMultiOptionOrUnknownField_ReturnsValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, type, _, _) = await CreateReadyProjectAndType(ct);
        var field = await CreateField(type.Id, $"labels-{Guid.NewGuid()}", WorkItemFieldDataType.MultiOption, required: false, defaultValue: null, ct);

        var multiOption = await PostQuery(new QueryWorkItemsRequest(null, new WorkItemSortRequest(WorkItemSortBy.Field, field.Id)), ct);
        var unknown = await PostQuery(new QueryWorkItemsRequest(null, new WorkItemSortRequest(WorkItemSortBy.Field, Guid.NewGuid())), ct);

        await AssertValidationError(multiOption, "Sort.FieldId", ct);
        await AssertValidationError(unknown, "Sort.FieldId", ct);
    }

    [Theory]
    [InlineData(-1, 50, "offset")]
    [InlineData(0, 0, "limit")]
    [InlineData(0, 201, "limit")]
    public async Task Query_OffsetOrLimitOutOfRange_ReturnsValidationError(int offset, int limit, string key)
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await PostQuery(new QueryWorkItemsRequest(null), ct, offset, limit);

        await AssertValidationError(response, key, ct);
    }

    [Fact]
    public async Task Query_UnknownEnumValue_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var content = new StringContent("""{ "filter": { "statusCategories": ["Someday"] } }""", Encoding.UTF8, "application/json");

        var response = await Fixture.Client.PostAsync("/work-items/query", content, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Query_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, "/work-items/query", ct);
    }

    #endregion

    private static WorkItemFilterRequest ForField(Guid? projectId, Guid fieldId, FieldConditionOp op, params string[] values)
        => new(ProjectIds: projectId is null ? null : [projectId.Value], Fields: [new FieldConditionRequest(fieldId, op, values)]);

    /// <summary>A second type, with its own To Do initial status, opted into the project.</summary>
    private async Task<GetWorkItemTypeResponse> CreateSecondType(Guid projectId, CancellationToken ct)
    {
        var toDo = await CreateStatus($"To Do-{Guid.NewGuid()}", StatusCategory.ToDo, ct);
        var type = await CreateType($"Test-Type-{Guid.NewGuid()}", null, ct);
        await AddStatusToType(type.Id, toDo.Id, ct);
        await SetInitialStatus(type.Id, toDo.Id, ct);
        await OptInProjectToType(projectId, type.Id, ct);
        return type;
    }
}
