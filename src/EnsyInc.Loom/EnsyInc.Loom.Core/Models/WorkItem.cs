namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A unit of work tracked within a project, typed by a <see cref="TplWorkItem"/>.
/// </summary>
public sealed record WorkItem : BaseModel
{
    public required Guid ProjectId { get; init; }

    public required Guid TypeId { get; init; }

    public required Guid StatusId { get; init; }

    public Guid? ParentId { get; init; }

    public Guid? AssignedToId { get; init; }

    /// <summary>
    /// The sprint the item is currently in, or null when it is in the backlog.
    /// </summary>
    public Guid? SprintId { get; init; }

    public required Guid CreatedById { get; init; }

    /// <summary>
    /// Assigned from <see cref="Project.NextItemNumber"/>; unique within the
    /// project. Combined with <see cref="Project.Key"/> for the readable key.
    /// </summary>
    public required int Number { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public decimal? Points { get; init; }
}
