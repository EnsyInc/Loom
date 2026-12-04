namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A custom field value set on a work item. Exactly one value column is
/// populated, matching the field's <see cref="WorkItemFieldDataType"/>.
/// </summary>
public sealed record WorkItemField : BaseModel
{
    public required Guid WorkItemId { get; init; }

    public required Guid FieldId { get; init; }

    public string? ValueText { get; init; }

    public decimal? ValueNumber { get; init; }

    public DateTime? ValueDate { get; init; }

    public bool? ValueBool { get; init; }

    /// <summary>
    /// Set for <see cref="WorkItemFieldDataType.Option"/> and
    /// <see cref="WorkItemFieldDataType.MultiOption"/> fields.
    /// </summary>
    public Guid? ValueOptionId { get; init; }

    /// <summary>
    /// Set for <see cref="WorkItemFieldDataType.User"/> fields.
    /// </summary>
    public Guid? ValueUserId { get; init; }
}
