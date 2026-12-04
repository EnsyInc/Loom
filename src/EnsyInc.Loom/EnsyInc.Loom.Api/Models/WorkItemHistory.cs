using EnsyInc.Loom.Core.Models;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>One property's change within a revision.</summary>
/// <param name="Property">Which property changed.</param>
/// <param name="FieldId">The custom field that changed. Set only when <paramref name="Property"/> is <c>Field</c>.</param>
/// <param name="RelationshipTypeId">The link's relationship type. Set only when <paramref name="Property"/> is <c>Link</c>.</param>
/// <param name="OldRefId">The id the old value refers to (a user, status, work item or option), if any. For a link, the other item when the link was removed.</param>
/// <param name="NewRefId">The id the new value refers to, if any. For a link, the other item when the link was added.</param>
/// <param name="OldValue">The old value as it read when the change was made, or null if there was none.</param>
/// <param name="NewValue">The new value as it read when the change was made, or null if it was cleared.</param>
[PublicAPI]
public sealed record GetWorkItemRevisionChangeResponse(
    WorkItemRevisionProperty Property,
    Guid? FieldId,
    Guid? RelationshipTypeId,
    Guid? OldRefId,
    Guid? NewRefId,
    string? OldValue,
    string? NewValue);

/// <summary>One recorded change event on a work item.</summary>
/// <param name="Id">The revision's unique identifier.</param>
/// <param name="Kind">Whether the item was created, updated or deleted.</param>
/// <param name="ChangedById">The user who made the change.</param>
/// <param name="ChangedAt">When the change was made, in UTC.</param>
/// <param name="Changes">The properties that changed. Initial values for a creation; empty for a deletion.</param>
[PublicAPI]
public sealed record GetWorkItemRevisionResponse(
    Guid Id,
    WorkItemRevisionKind Kind,
    Guid ChangedById,
    DateTime ChangedAt,
    IEnumerable<GetWorkItemRevisionChangeResponse> Changes);

/// <summary>A work item's history.</summary>
/// <param name="Revisions">The revisions, oldest first.</param>
[PublicAPI]
public sealed record GetWorkItemHistoryResponse(IEnumerable<GetWorkItemRevisionResponse> Revisions);
