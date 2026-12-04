using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>Fields for creating a new relationship type.</summary>
/// <param name="Name">The label seen from the source item's side, e.g. "blocks".</param>
/// <param name="InverseName">The label seen from the target item's side, e.g. "is blocked by". Omit (null) for a symmetric type such as "relates to".</param>
[PublicAPI]
public sealed record CreateRelationshipTypeRequest(string Name, string? InverseName);

/// <summary>Fields for updating an existing relationship type.</summary>
/// <param name="Name">The label seen from the source item's side.</param>
/// <param name="InverseName">The label seen from the target item's side; null for a symmetric type. Can only switch between null and non-null while no links use the type.</param>
[PublicAPI]
public sealed record UpdateRelationshipTypeRequest(string Name, string? InverseName);

/// <summary>A single relationship type.</summary>
/// <param name="Id">The type's unique identifier.</param>
/// <param name="Name">The label seen from the source item's side.</param>
/// <param name="InverseName">The label seen from the target item's side; null when the type is symmetric.</param>
/// <param name="IsSymmetric">Whether the type reads the same from both sides.</param>
/// <param name="CreatedAt">When the type was created, in UTC.</param>
/// <param name="UpdatedAt">When the type was last updated, in UTC. Populated when the type is created.</param>
[PublicAPI]
public sealed record GetRelationshipTypeResponse(
    Guid Id,
    string Name,
    string? InverseName,
    bool IsSymmetric,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary>A list of relationship types.</summary>
/// <param name="RelationshipTypes">The relationship types.</param>
[PublicAPI]
public sealed record GetRelationshipTypesResponse(IEnumerable<GetRelationshipTypeResponse> RelationshipTypes);
