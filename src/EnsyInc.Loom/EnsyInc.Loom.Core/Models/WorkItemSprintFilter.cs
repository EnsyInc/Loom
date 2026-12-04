namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// Matches items currently in any of <see cref="SprintIds"/>, or in the active sprint of their own
/// project when <see cref="Active"/> is set, or in no sprint when <see cref="Backlog"/> is set.
/// </summary>
public sealed record WorkItemSprintFilter(IReadOnlyList<Guid>? SprintIds, bool Active, bool Backlog);
