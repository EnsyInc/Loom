using EnsyInc.Loom.Core.Models;

using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record ProjectMemberEntity : DbEntity
{
    public required Guid ProjectId { get; init; }

    public required Guid UserId { get; init; }

    public required ProjectRole Role { get; init; }
}
