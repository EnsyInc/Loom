using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface ISprintsService
{
    public Task<Result<IEnumerable<Sprint>>> ListSprints(Guid projectId, CancellationToken ct);

    public Task<Result<Sprint>> GetSprint(Guid id, CancellationToken ct);

    public Task<Result<Sprint>> CreateSprint(Sprint sprint, CancellationToken ct);

    public Task<Result<Sprint>> UpdateSprint(Guid id, string name, DateOnly startDate, DateOnly endDate, decimal? capacity, CancellationToken ct);

    public Task<Result> SoftDeleteSprint(Guid id, CancellationToken ct);

    public Task<Result<Sprint>> StartSprint(Guid id, CancellationToken ct);

    /// <summary>
    /// Closes an active sprint. In the same transaction, each of its work items is settled by status
    /// category: done items stay attached to the closed sprint; the rest move to the project's next
    /// planned sprint (earliest start date), or back to the backlog when there is none. Every moved
    /// item records the move in its history, made by <paramref name="actorId"/>.
    /// </summary>
    public Task<Result<SprintCloseResult>> CloseSprint(Guid id, Guid actorId, CancellationToken ct);
}
