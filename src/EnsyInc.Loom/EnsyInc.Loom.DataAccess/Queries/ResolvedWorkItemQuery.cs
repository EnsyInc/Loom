using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.DataAccess.Queries;

/// <summary>
/// A work item filter whose placeholders have been resolved (<c>me</c> replaced by the caller's id)
/// and whose field conditions have been validated and turned into <see cref="FieldPredicate"/>s, ready
/// for <see cref="Abstractions.IWorkItemQueryRepo"/> to translate into SQL. Every part that is set must
/// match (AND); a part left null doesn't restrict the results.
/// </summary>
public sealed record ResolvedWorkItemQuery
{
    /// <summary>
    /// Restricts the results to one project on top of <see cref="ProjectIds"/> (e.g. a saved query tied to a project).
    /// </summary>
    public Guid? ScopeProjectId { get; init; }

    /// <summary>
    /// The projects whose items the caller may see, ANDed in on top of everything else; null for a caller who can
    /// see every project (a site admin). Empty means nothing matches.
    /// </summary>
    public IReadOnlyCollection<Guid>? VisibleProjectIds { get; init; }

    public IReadOnlyList<Guid>? ProjectIds { get; init; }

    public IReadOnlyList<Guid>? TypeIds { get; init; }

    public IReadOnlyList<Guid>? StatusIds { get; init; }

    public IReadOnlyList<StatusCategory>? StatusCategories { get; init; }

    public ResolvedAssigneeFilter? Assignee { get; init; }

    public ResolvedSprintFilter? Sprint { get; init; }

    public IReadOnlyList<Guid>? ParentIds { get; init; }

    public IReadOnlyList<FieldPredicate> FieldPredicates { get; init; } = [];

    /// <summary>
    /// The sort, or null for the default order (status category, then status name).
    /// Ties are always broken by project key, then item number.
    /// </summary>
    public ResolvedWorkItemSort? Sort { get; init; }
}

/// <summary>Matches items assigned to any of <see cref="UserIds"/>, or to nobody when <see cref="Unassigned"/> is set.</summary>
public sealed record ResolvedAssigneeFilter(IReadOnlyList<Guid> UserIds, bool Unassigned);

/// <summary>
/// Matches items in any of <see cref="SprintIds"/>, or in their own project's active sprint when
/// <see cref="Active"/> is set, or in no sprint when <see cref="Backlog"/> is set.
/// </summary>
public sealed record ResolvedSprintFilter(IReadOnlyList<Guid> SprintIds, bool Active, bool Backlog);

/// <summary>
/// Sort by <see cref="By"/>; for <see cref="WorkItemSortBy.Field"/>, by the value of <see cref="FieldId"/>,
/// whose type is <see cref="FieldDataType"/>.
/// </summary>
public sealed record ResolvedWorkItemSort(WorkItemSortBy By, Guid? FieldId, WorkItemFieldDataType? FieldDataType, bool Descending);
