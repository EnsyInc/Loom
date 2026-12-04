using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record WorkItemRelEntity : DbEntity
{
    public required Guid TypeId { get; init; }

    public required Guid SourceId { get; init; }

    public required Guid TargetId { get; init; }
}
