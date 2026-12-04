using EnsyInc.Loom.Core.Models;

using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record WorkItemRevisionChangeEntity : DbEntity
{
    public required Guid RevisionId { get; init; }

    public required WorkItemRevisionProperty Property { get; init; }

    public Guid? FieldId { get; init; }

    public Guid? RelTypeId { get; init; }

    public Guid? OldRefId { get; init; }

    public Guid? NewRefId { get; init; }

    public string? OldValue { get; init; }

    public string? NewValue { get; init; }
}
