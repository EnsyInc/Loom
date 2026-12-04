namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A time-boxed iteration within a project that work items are planned into.
/// </summary>
public sealed record Sprint : BaseModel
{
    public required Guid ProjectId { get; init; }

    /// <summary>
    /// Unique among the project's sprints.
    /// </summary>
    public required string Name { get; init; }

    public required DateOnly StartDate { get; init; }

    /// <summary>
    /// The sprint's last day. Never before <see cref="StartDate"/>.
    /// </summary>
    public required DateOnly EndDate { get; init; }

    /// <summary>
    /// How many points the team plans to complete in the sprint, if set.
    /// </summary>
    public decimal? Capacity { get; init; }

    /// <summary>
    /// Changed only by starting or closing the sprint.
    /// </summary>
    public required SprintState State { get; init; }

    public DateTime? StartedAt { get; init; }

    public DateTime? ClosedAt { get; init; }
}
