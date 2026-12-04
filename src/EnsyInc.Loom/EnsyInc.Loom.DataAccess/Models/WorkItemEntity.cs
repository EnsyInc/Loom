using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record WorkItemEntity : DbEntity
{
    public required Guid ProjectId { get; init; }

    public required Guid TypeId { get; init; }

    public required Guid StatusId { get; init; }

    public Guid? ParentId { get; init; }

    public Guid? AssignedToId { get; init; }

    public Guid? SprintId { get; init; }

    public required Guid CreatedById { get; init; }

    public required int Number { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public decimal? Points { get; init; }
}
