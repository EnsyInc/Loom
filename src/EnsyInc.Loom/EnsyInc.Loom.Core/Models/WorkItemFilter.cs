namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A structured work item filter. Every part that is set must match (AND); within a part, any of
/// its values matches (OR). A part left null doesn't restrict the results.
/// </summary>
public sealed record WorkItemFilter
{
    public IReadOnlyList<Guid>? ProjectIds { get; init; }

    public IReadOnlyList<Guid>? TypeIds { get; init; }

    public IReadOnlyList<Guid>? StatusIds { get; init; }

    public IReadOnlyList<StatusCategory>? StatusCategories { get; init; }

    public WorkItemAssigneeFilter? Assignee { get; init; }

    public WorkItemSprintFilter? Sprint { get; init; }

    public IReadOnlyList<Guid>? ParentIds { get; init; }

    public IReadOnlyList<WorkItemFieldCondition>? Fields { get; init; }
}
