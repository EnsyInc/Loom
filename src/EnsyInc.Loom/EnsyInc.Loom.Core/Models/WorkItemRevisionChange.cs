namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// One property's change within a <see cref="WorkItemRevision"/>. The ref ids point at whatever the
/// property references (a user, status, work item or option), and the values are a display
/// snapshot taken when the change was made, so history stays readable after those rows change.
/// </summary>
public sealed record WorkItemRevisionChange : BaseModel
{
    public required Guid RevisionId { get; init; }

    public required WorkItemRevisionProperty Property { get; init; }

    /// <summary>The custom field changed. Set only for <see cref="WorkItemRevisionProperty.Field"/>.</summary>
    public Guid? FieldId { get; init; }

    /// <summary>The relationship type of the link. Set only for <see cref="WorkItemRevisionProperty.Link"/>.</summary>
    public Guid? RelTypeId { get; init; }

    public Guid? OldRefId { get; init; }

    public Guid? NewRefId { get; init; }

    public string? OldValue { get; init; }

    public string? NewValue { get; init; }
}
