namespace EnsyInc.Loom.ServiceTests.Models;

// Defaults on every part so a test names only the parts it filters on.
public sealed record WorkItemFilterRequest(
    IEnumerable<Guid>? ProjectIds = null,
    IEnumerable<Guid>? TypeIds = null,
    IEnumerable<Guid>? StatusIds = null,
    IEnumerable<StatusCategory>? StatusCategories = null,
    AssigneeFilterRequest? Assignee = null,
    SprintFilterRequest? Sprint = null,
    IEnumerable<Guid>? ParentIds = null,
    IEnumerable<FieldConditionRequest>? Fields = null);

public sealed record AssigneeFilterRequest(
    IEnumerable<Guid>? UserIds = null,
    bool? Me = null,
    bool? Unassigned = null);

public sealed record SprintFilterRequest(
    IEnumerable<Guid>? SprintIds = null,
    bool? Active = null,
    bool? Backlog = null);

public sealed record FieldConditionRequest(Guid FieldId, FieldConditionOp Op, IEnumerable<string>? Values = null);

public sealed record WorkItemSortRequest(WorkItemSortBy By, Guid? FieldId = null, SortDirection? Direction = null);

public sealed record QueryWorkItemsRequest(WorkItemFilterRequest? Filter, WorkItemSortRequest? Sort = null);

public sealed record QueryWorkItemsResponse(
    IEnumerable<GetWorkItemResponse> Items,
    int Total,
    int Offset,
    int Limit,
    IEnumerable<string> Warnings);
