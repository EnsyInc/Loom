namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A user's membership of a project, with their role in it. A user has at most one (live) membership per project.
/// </summary>
public sealed record ProjectMember : BaseModel
{
    public required Guid ProjectId { get; init; }

    public required Guid UserId { get; init; }

    public required ProjectRole Role { get; init; }
}
