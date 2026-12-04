namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record WorkItemFieldValueRequest(
    Guid FieldId,
    string? ValueText,
    decimal? ValueNumber,
    DateTime? ValueDate,
    bool? ValueBool,
    Guid? ValueOptionId,
    Guid? ValueUserId);

public sealed record CreateWorkItemRequest(
    Guid ProjectId,
    Guid TypeId,
    string Title,
    string? Description,
    decimal? Points,
    Guid? ParentId,
    Guid? AssignedToId,
    IEnumerable<WorkItemFieldValueRequest>? FieldValues);

public sealed record UpdateWorkItemRequest(
    string Title,
    string? Description,
    decimal? Points,
    Guid? AssignedToId);

public sealed record TransitionWorkItemStatusRequest(Guid StatusId);

public sealed record SetWorkItemParentRequest(Guid? ParentId);

public sealed record SetWorkItemSprintRequest(Guid? SprintId);

public sealed record GetWorkItemResponse(
    Guid Id,
    string Key,
    Guid ProjectId,
    Guid TypeId,
    Guid StatusId,
    Guid? ParentId,
    Guid? AssignedToId,
    Guid? SprintId,
    Guid CreatedById,
    int Number,
    string Title,
    string? Description,
    decimal? Points,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record GetWorkItemsResponse(IEnumerable<GetWorkItemResponse> WorkItems);
