namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record CreateWorkItemLinkRequest(Guid RelationshipTypeId, Guid TargetWorkItemId);

public sealed record GetWorkItemLinkResponse(
    Guid Id,
    Guid RelationshipTypeId,
    string Label,
    Guid RelatedWorkItemId,
    bool IsOutgoing,
    DateTime CreatedAt);

public sealed record GetWorkItemLinksResponse(IEnumerable<GetWorkItemLinkResponse> Links);
