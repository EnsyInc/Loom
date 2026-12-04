using EnsyInc.Loom.Core.Models;

using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record SprintEntity : DbEntity
{
    public required Guid ProjectId { get; init; }

    public required string Name { get; init; }

    public required DateOnly StartDate { get; init; }

    public required DateOnly EndDate { get; init; }

    public decimal? Capacity { get; init; }

    public required SprintState State { get; init; }

    public DateTime? StartedAt { get; init; }

    public DateTime? ClosedAt { get; init; }
}
