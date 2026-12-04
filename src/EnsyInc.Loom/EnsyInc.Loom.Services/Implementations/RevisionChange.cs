using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// One property change to record via <see cref="WorkItemHistoryWriter"/>. The ref ids point at
/// whatever the property references; the values are the display snapshot (see
/// <see cref="WorkItemRevisionChange"/>). <see cref="FieldId"/> is set only for
/// <see cref="WorkItemRevisionProperty.Field"/>, <see cref="RelTypeId"/> only for
/// <see cref="WorkItemRevisionProperty.Link"/>.
/// </summary>
internal sealed record RevisionChange(
    WorkItemRevisionProperty Property,
    Guid? OldRefId,
    string? OldValue,
    Guid? NewRefId,
    string? NewValue,
    Guid? FieldId = null,
    Guid? RelTypeId = null);
