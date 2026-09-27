using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record ProjectEntity : DbEntity
{
    public required string Name { get; init; }

    public required string Key { get; init; }

    public required int NextItemNumber { get; init; }
}
