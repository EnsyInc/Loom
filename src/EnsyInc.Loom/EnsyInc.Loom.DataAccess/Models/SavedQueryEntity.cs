using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record SavedQueryEntity : DbEntity
{
    public required Guid OwnerId { get; init; }

    public required string Name { get; init; }

    public Guid? ProjectId { get; init; }

    public required bool IsShared { get; init; }

    /// <summary>
    /// The query's filter and sort, as JSON (see <see cref="Mappers.SavedQueryMapper"/>).
    /// </summary>
    public required string Definition { get; init; }
}
