using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <summary>
/// Manages a project's sprints. Reading them needs any role in the project; changing them (create, update, delete,
/// start, close) needs Contributor. To a caller who can't see the project, its sprints don't exist.
/// </summary>
public interface ISprintsService
{
    public Task<Result<IEnumerable<Sprint>>> ListSprints(Caller caller, Guid projectId, CancellationToken ct);

    public Task<Result<Sprint>> GetSprint(Caller caller, Guid id, CancellationToken ct);

    public Task<Result<Sprint>> CreateSprint(Caller caller, Sprint sprint, CancellationToken ct);

    public Task<Result<Sprint>> UpdateSprint(Caller caller, Guid id, string name, DateOnly startDate, DateOnly endDate, decimal? capacity, CancellationToken ct);

    /// <summary>
    /// Deletes a sprint. Idempotent: a sprint that doesn't exist, or that is in a project the caller can't see, is
    /// (to them) already deleted.
    /// </summary>
    public Task<Result> SoftDeleteSprint(Caller caller, Guid id, CancellationToken ct);

    public Task<Result<Sprint>> StartSprint(Caller caller, Guid id, CancellationToken ct);

    /// <summary>
    /// Closes an active sprint. In the same transaction, each of its work items is settled by status
    /// category: done items stay attached to the closed sprint; the rest move to the project's next
    /// planned sprint (earliest start date), or back to the backlog when there is none. Every moved
    /// item records the move in its history, made by <paramref name="caller"/>.
    /// </summary>
    public Task<Result<SprintCloseResult>> CloseSprint(Caller caller, Guid id, CancellationToken ct);
}
