namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record CreateRelationshipTypeRequest(string Name, string? InverseName);

public sealed record UpdateRelationshipTypeRequest(string Name, string? InverseName);

public sealed record GetRelationshipTypeResponse(
    Guid Id,
    string Name,
    string? InverseName,
    bool IsSymmetric,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record GetRelationshipTypesResponse(IEnumerable<GetRelationshipTypeResponse> RelationshipTypes);
