namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A kind of peer link between two work items, e.g. "blocks" / "is blocked by". Global, not
/// scoped to a project, so links can cross projects.
/// </summary>
public sealed record WorkItemRelType : BaseModel
{
    /// <summary>The label seen from the source item's side, e.g. "blocks".</summary>
    public required string Name { get; init; }

    /// <summary>
    /// The label seen from the target item's side, e.g. "is blocked by". Null means the type is
    /// symmetric ("relates to"): it reads the same from both sides.
    /// </summary>
    public string? InverseName { get; init; }

    public bool IsSymmetric => InverseName is null;
}
