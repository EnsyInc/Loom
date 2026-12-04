using System.Text.Json.Serialization;

using EnsyInc.Loom.Core.Models;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>
/// A structured work item filter. Every part that is set must match (AND); within a part, any of its
/// values matches (OR). Leave a part out (or null) for no restriction; an empty list is rejected.
/// </summary>
/// <param name="ProjectIds">Only items in any of these projects.</param>
/// <param name="TypeIds">Only items of any of these types.</param>
/// <param name="StatusIds">Only items with any of these statuses.</param>
/// <param name="StatusCategories">Only items whose status is in any of these categories.</param>
/// <param name="Assignee">Only items with a matching assignee.</param>
/// <param name="Sprint">Only items in a matching sprint (or the backlog).</param>
/// <param name="ParentIds">Only direct children of any of these items.</param>
/// <param name="Fields">Conditions on custom field values, at most 20. Every one must match.</param>
[PublicAPI]
public sealed record WorkItemFilterRequest(
    IEnumerable<Guid>? ProjectIds,
    IEnumerable<Guid>? TypeIds,
    IEnumerable<Guid>? StatusIds,
    IEnumerable<StatusCategory>? StatusCategories,
    AssigneeFilterRequest? Assignee,
    SprintFilterRequest? Sprint,
    IEnumerable<Guid>? ParentIds,
    IEnumerable<FieldConditionRequest>? Fields);

/// <summary>Matches items assigned to any of <paramref name="UserIds"/>, OR to the caller if <paramref name="Me"/>, OR to nobody if <paramref name="Unassigned"/>. At least one must be set.</summary>
/// <param name="UserIds">Items assigned to any of these users.</param>
/// <param name="Me">True for items assigned to the caller (whoever runs the query).</param>
/// <param name="Unassigned">True for items assigned to nobody.</param>
[PublicAPI]
public sealed record AssigneeFilterRequest(
    IEnumerable<Guid>? UserIds,
    bool? Me,
    bool? Unassigned);

/// <summary>Matches items in any of <paramref name="SprintIds"/>, OR in their project's active sprint if <paramref name="Active"/>, OR in no sprint if <paramref name="Backlog"/>. At least one must be set.</summary>
/// <param name="SprintIds">Items currently in any of these sprints.</param>
/// <param name="Active">True for items in the active sprint of their own project.</param>
/// <param name="Backlog">True for items in no sprint.</param>
[PublicAPI]
public sealed record SprintFilterRequest(
    IEnumerable<Guid>? SprintIds,
    bool? Active,
    bool? Backlog);

/// <summary>
/// A condition on a custom field. <paramref name="Values"/> are strings parsed per the field's data type:
/// Text takes Equals/Contains (1 value); Number and Date/DateTime take Equals/Lt/Lte/Gt/Gte (1 invariant-culture
/// decimal or ISO-8601 date) or Between (2 values, inclusive, min &lt;= max); Bool takes Equals ("true"/"false");
/// Option takes AnyOf (1+ option ids) or Lt/Lte/Gt/Gte (1 option id, compared by option rank); MultiOption
/// takes AnyOf/AllOf (1+ option ids); User takes AnyOf (1+ user ids and/or "me"). Any field takes IsEmpty
/// (items whose type has the field but no value for it) and IsNotEmpty, with no values.
/// </summary>
/// <param name="FieldId">The field.</param>
/// <param name="Op">How to compare.</param>
/// <param name="Values">What to compare with.</param>
[PublicAPI]
public sealed record FieldConditionRequest(
    [property: JsonRequired] Guid FieldId,
    [property: JsonRequired] FieldConditionOp Op,
    IEnumerable<string>? Values);

/// <summary>How to order the results. Ties are always broken by project key, then item number.</summary>
/// <param name="By">The sort key. Status sorts by category, then name. Field sorts by the field's value (options by rank; MultiOption fields can't be sorted by). Items with no value sort last in either direction.</param>
/// <param name="FieldId">The field to sort by; required when <paramref name="By"/> is Field, and only then.</param>
/// <param name="Direction">Asc (the default) or Desc.</param>
[PublicAPI]
public sealed record WorkItemSortRequest(
    [property: JsonRequired] WorkItemSortBy By,
    Guid? FieldId,
    SortDirection? Direction);

/// <summary>A work item query: a filter and an optional sort.</summary>
/// <param name="Filter">The filter. Null or left out matches every work item.</param>
/// <param name="Sort">The sort. Left out, items are ordered by status category, then status name.</param>
[PublicAPI]
public sealed record QueryWorkItemsRequest(
    WorkItemFilterRequest? Filter,
    WorkItemSortRequest? Sort);

/// <summary>One page of a work item query's results.</summary>
/// <param name="Items">The page's items, in query order.</param>
/// <param name="Total">How many items match across all pages.</param>
/// <param name="Offset">How many matching items were skipped before this page.</param>
/// <param name="Limit">The most items a page holds.</param>
/// <param name="Warnings">Why parts of the query were ignored: conditions that no longer validate match nothing, and a sort that no longer validates falls back to the default order.</param>
[PublicAPI]
public sealed record QueryWorkItemsResponse(
    IEnumerable<GetWorkItemResponse> Items,
    int Total,
    int Offset,
    int Limit,
    IEnumerable<string> Warnings);
