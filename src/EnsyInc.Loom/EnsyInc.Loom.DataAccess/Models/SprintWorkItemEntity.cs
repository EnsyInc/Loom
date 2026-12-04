using EnsyInc.Loom.Core.Models;

using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record SprintWorkItemEntity : DbEntity
{
    public required Guid SprintId { get; init; }

    public required Guid WorkItemId { get; init; }

    public required DateTime JoinedAt { get; init; }

    public DateTime? LeftAt { get; init; }

    public SprintExitReason? ExitReason { get; init; }

    public Guid? CarriedOverFromSprintId { get; init; }
}
