namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// One stint of a work item in a sprint: from when it joined to when (and why) it left.
/// An item has at most one open stint (<see cref="LeftAt"/> null) at a time.
/// </summary>
public sealed record SprintWorkItem : BaseModel
{
    public required Guid SprintId { get; init; }

    public required Guid WorkItemId { get; init; }

    public required DateTime JoinedAt { get; init; }

    /// <summary>
    /// When the stint ended, or null while the item is still in the sprint.
    /// </summary>
    public DateTime? LeftAt { get; init; }

    /// <summary>
    /// Why the stint ended. Set together with <see cref="LeftAt"/>.
    /// </summary>
    public SprintExitReason? ExitReason { get; init; }

    /// <summary>
    /// The sprint the item was carried over from, when the stint was opened by a carryover.
    /// </summary>
    public Guid? CarriedOverFromSprintId { get; init; }
}
