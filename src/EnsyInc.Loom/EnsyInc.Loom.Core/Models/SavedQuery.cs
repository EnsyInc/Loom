namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A named work item query (a filter and an optional sort) belonging to the user who created it.
/// Private to its owner unless <see cref="IsShared"/>; only the owner can change or delete it.
/// </summary>
public sealed record SavedQuery : BaseModel
{
    public required Guid OwnerId { get; init; }

    /// <summary>
    /// Unique among the owner's saved queries.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The project the query is tied to, if any. When set, running the query only matches that project's items.
    /// </summary>
    public Guid? ProjectId { get; init; }

    /// <summary>
    /// Whether every signed-in user can see and run the query.
    /// </summary>
    public required bool IsShared { get; init; }

    public required WorkItemFilter Filter { get; init; }

    public WorkItemSort? Sort { get; init; }
}
