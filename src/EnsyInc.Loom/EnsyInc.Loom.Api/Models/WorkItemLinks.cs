using System.Text.Json.Serialization;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>Fields for linking a work item to another.</summary>
/// <param name="RelationshipTypeId">The relationship type, e.g. "blocks".</param>
/// <param name="TargetWorkItemId">The item on the other end. May be in a different project.</param>
[PublicAPI]
public sealed record CreateWorkItemLinkRequest(
    [property: JsonRequired] Guid RelationshipTypeId,
    [property: JsonRequired] Guid TargetWorkItemId);

/// <summary>A link, as seen from the work item it was requested for.</summary>
/// <param name="Id">The link's unique identifier.</param>
/// <param name="RelationshipTypeId">The relationship type's id.</param>
/// <param name="Label">How the link reads from this item's side: the type's name if this item is the source, its inverse name if it's the target. Symmetric types read the same from both sides.</param>
/// <param name="RelatedWorkItemId">The item on the other end.</param>
/// <param name="IsOutgoing">Whether this item is the link's source. Always meaningful for directional types; for symmetric types the stored direction is arbitrary.</param>
/// <param name="CreatedAt">When the link was created, in UTC.</param>
[PublicAPI]
public sealed record GetWorkItemLinkResponse(
    Guid Id,
    Guid RelationshipTypeId,
    string Label,
    Guid RelatedWorkItemId,
    bool IsOutgoing,
    DateTime CreatedAt);

/// <summary>A work item's links.</summary>
/// <param name="Links">The links, oldest first.</param>
[PublicAPI]
public sealed record GetWorkItemLinksResponse(IEnumerable<GetWorkItemLinkResponse> Links);
