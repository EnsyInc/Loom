using EnsyNet.DataAccess.Abstractions.Models;

namespace EnsyInc.Loom.DataAccess.Models;

public sealed record WorkItemFieldEntity : DbEntity
{
    public required Guid WorkItemId { get; init; }

    public required Guid FieldId { get; init; }

    public string? ValueText { get; init; }

    public decimal? ValueNumber { get; init; }

    public DateTime? ValueDate { get; init; }

    public bool? ValueBool { get; init; }

    public Guid? ValueOptionId { get; init; }

    public Guid? ValueUserId { get; init; }
}
