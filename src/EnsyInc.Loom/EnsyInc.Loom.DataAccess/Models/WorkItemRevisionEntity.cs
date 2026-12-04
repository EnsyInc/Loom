using EnsyInc.Loom.Core.Models;

using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record WorkItemRevisionEntity : DbEntity
{
    public required Guid WorkItemId { get; init; }

    public required Guid ChangedById { get; init; }

    public required WorkItemRevisionKind Kind { get; init; }
}
