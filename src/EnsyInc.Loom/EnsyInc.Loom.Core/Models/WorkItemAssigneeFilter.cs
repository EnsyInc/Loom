namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// Matches items assigned to any of <see cref="UserIds"/>, or to the caller when <see cref="Me"/>
/// is set, or to nobody when <see cref="Unassigned"/> is set.
/// </summary>
public sealed record WorkItemAssigneeFilter(IReadOnlyList<Guid>? UserIds, bool Me, bool Unassigned);
