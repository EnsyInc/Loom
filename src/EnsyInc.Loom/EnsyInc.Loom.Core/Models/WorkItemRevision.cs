namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// One recorded change event on a work item: who made it, when (<see cref="BaseModel.CreatedAt"/>),
/// and what kind. Append-only: revisions are never updated or deleted.
/// </summary>
public sealed record WorkItemRevision : BaseModel
{
    public required Guid WorkItemId { get; init; }

    public required Guid ChangedById { get; init; }

    public required WorkItemRevisionKind Kind { get; init; }
}
