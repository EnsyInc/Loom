namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A peer link between two work items, typed by a <see cref="WorkItemRelType"/>. For a symmetric
/// type the lower id is always stored as the source, so one pair has at most one row per type.
/// </summary>
public sealed record WorkItemRel : BaseModel
{
    public required Guid TypeId { get; init; }

    public required Guid SourceId { get; init; }

    public required Guid TargetId { get; init; }
}
