namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record GetWorkItemRevisionChangeResponse(
    WorkItemRevisionProperty Property,
    Guid? FieldId,
    Guid? RelationshipTypeId,
    Guid? OldRefId,
    Guid? NewRefId,
    string? OldValue,
    string? NewValue);

public sealed record GetWorkItemRevisionResponse(
    Guid Id,
    WorkItemRevisionKind Kind,
    Guid ChangedById,
    DateTime ChangedAt,
    IEnumerable<GetWorkItemRevisionChangeResponse> Changes);

public sealed record GetWorkItemHistoryResponse(IEnumerable<GetWorkItemRevisionResponse> Revisions);
