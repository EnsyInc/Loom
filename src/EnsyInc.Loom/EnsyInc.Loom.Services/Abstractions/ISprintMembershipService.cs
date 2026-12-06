using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <summary>
/// Reads of which work items were in which sprints, and when. Each needs any role in the sprint's (or item's)
/// project; to a caller who can't see the project, the sprint or item doesn't exist.
/// </summary>
public interface ISprintMembershipService
{
    /// <summary>
    /// Gets every stint of a live work item in the sprint, current and past, ordered by when it joined.
    /// Fails with <see cref="Core.Errors.SprintNotFoundError"/> if the sprint doesn't exist or is in a project
    /// <paramref name="caller"/> can't see.
    /// </summary>
    public Task<Result<IEnumerable<SprintItem>>> ListSprintItems(Caller caller, Guid sprintId, CancellationToken ct);

    /// <summary>
    /// Gets the work item's stints in sprints, ordered by when it joined. Stints in sprints that were
    /// since deleted are left out. Fails with <see cref="Core.Errors.WorkItemNotFoundError"/> if the item
    /// doesn't exist or is in a project <paramref name="caller"/> can't see.
    /// </summary>
    public Task<Result<IEnumerable<WorkItemSprintStint>>> ListWorkItemSprints(Caller caller, Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Computes the sprint's burndown per UTC day from its membership rows and its items' history (see
    /// <c>SprintBurndownCalculator</c>). Fails with <see cref="Core.Errors.SprintNotFoundError"/> if the
    /// sprint doesn't exist or is in a project <paramref name="caller"/> can't see.
    /// </summary>
    public Task<Result<SprintBurndown>> GetBurndown(Caller caller, Guid sprintId, CancellationToken ct);
}
