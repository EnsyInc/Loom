using System.Text.Json.Serialization;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>A custom field value supplied when creating a work item.</summary>
/// <param name="FieldId">The field being set.</param>
/// <param name="ValueText">The value, for a Text field.</param>
/// <param name="ValueNumber">The value, for a Number field.</param>
/// <param name="ValueDate">The value, for a Date or DateTime field.</param>
/// <param name="ValueBool">The value, for a Bool field.</param>
/// <param name="ValueOptionId">The selected option, for an Option or MultiOption field.</param>
/// <param name="ValueUserId">The referenced user, for a User field.</param>
[PublicAPI]
public sealed record WorkItemFieldValueRequest(
    [property: JsonRequired] Guid FieldId,
    string? ValueText,
    decimal? ValueNumber,
    DateTime? ValueDate,
    bool? ValueBool,
    Guid? ValueOptionId,
    Guid? ValueUserId);

/// <summary>Fields for creating a new work item. Its number and status are assigned by the server.</summary>
/// <param name="ProjectId">The project the item belongs to.</param>
/// <param name="TypeId">The item's type. Must be one of the project's opted-in types.</param>
/// <param name="Title">The item's title.</param>
/// <param name="Description">The item's description, if any.</param>
/// <param name="Points">The item's size estimate, if any. Null means not estimated, which is different from 0.</param>
/// <param name="ParentId">The item's parent, if any. Must be in the same project.</param>
/// <param name="AssignedToId">The item's assignee, if any.</param>
/// <param name="FieldValues">Custom field values to set on creation. Every required field of the item's type must have a value here.</param>
[PublicAPI]
public sealed record CreateWorkItemRequest(
    [property: JsonRequired] Guid ProjectId,
    [property: JsonRequired] Guid TypeId,
    string Title,
    string? Description,
    decimal? Points,
    Guid? ParentId,
    Guid? AssignedToId,
    IEnumerable<WorkItemFieldValueRequest>? FieldValues);

/// <summary>Fields for updating a work item's title, description, points, and assignee. Its status and parent are set separately.</summary>
/// <param name="Title">The item's title.</param>
/// <param name="Description">The item's description, if any.</param>
/// <param name="Points">The item's size estimate, if any. Null means not estimated, which is different from 0.</param>
/// <param name="AssignedToId">The item's assignee, if any.</param>
[PublicAPI]
public sealed record UpdateWorkItemRequest(
    string Title,
    string? Description,
    decimal? Points,
    Guid? AssignedToId);

/// <summary>Fields for transitioning a work item to a new status.</summary>
/// <param name="StatusId">The status to move to. Must be an allowed transition from the item's current status.</param>
[PublicAPI]
public sealed record TransitionWorkItemStatusRequest(
    [property: JsonRequired] Guid StatusId);

/// <summary>Fields for setting a work item's parent.</summary>
/// <param name="ParentId">The new parent, or null to make the item top-level. Must be in the same project, and must not create a cycle.</param>
[PublicAPI]
public sealed record SetWorkItemParentRequest(
    Guid? ParentId);

/// <summary>Fields for moving a work item into a sprint or back to the backlog.</summary>
/// <param name="SprintId">The sprint to move to, or null for the backlog. Must be a planned or active sprint of the item's project.</param>
[PublicAPI]
public sealed record SetWorkItemSprintRequest(
    Guid? SprintId);

/// <summary>A single work item.</summary>
/// <param name="Id">The item's unique identifier.</param>
/// <param name="Key">The item's readable key (e.g. "LOOM-123").</param>
/// <param name="ProjectId">The project the item belongs to.</param>
/// <param name="TypeId">The item's type.</param>
/// <param name="StatusId">The item's current status.</param>
/// <param name="ParentId">The item's parent, if any.</param>
/// <param name="AssignedToId">The item's assignee, if any.</param>
/// <param name="SprintId">The sprint the item is currently in, or null when it is in the backlog. A done item stays attached to the sprint it was completed in after that sprint closes.</param>
/// <param name="CreatedById">The user who created the item.</param>
/// <param name="Number">The item's number within its project.</param>
/// <param name="Title">The item's title.</param>
/// <param name="Description">The item's description, if any.</param>
/// <param name="Points">The item's size estimate, if any.</param>
/// <param name="CreatedAt">When the item was created, in UTC.</param>
/// <param name="UpdatedAt">When the item was last updated, in UTC. Populated when the item is created.</param>
[PublicAPI]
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

/// <summary>A list of work items.</summary>
/// <param name="WorkItems">The work items.</param>
[PublicAPI]
public sealed record GetWorkItemsResponse(IEnumerable<GetWorkItemResponse> WorkItems);
