namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A condition on a custom field's value. <see cref="Values"/> are strings, parsed according to
/// the field's <see cref="WorkItemFieldDataType"/>.
/// </summary>
public sealed record WorkItemFieldCondition(Guid FieldId, FieldConditionOp Op, IReadOnlyList<string> Values);
