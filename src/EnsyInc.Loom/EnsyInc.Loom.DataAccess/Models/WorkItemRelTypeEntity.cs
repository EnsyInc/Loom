using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record WorkItemRelTypeEntity : DbEntity
{
    public required string Name { get; init; }

    public string? InverseName { get; init; }
}
