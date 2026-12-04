using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IWorkItemFieldsService
{
    Task<Result<IEnumerable<WorkItemField>>> ListFieldValues(Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Upserts the value of a non-<see cref="WorkItemFieldDataType.MultiOption"/> field. Use
    /// <see cref="AddMultiOptionValue"/>/<see cref="RemoveMultiOptionValue"/> for MultiOption fields,
    /// which store one row per selected option rather than one row per field.
    /// </summary>
    Task<Result<WorkItemField>> SetFieldValue(WorkItemField value, CancellationToken ct);

    /// <summary>
    /// Selects <paramref name="optionId"/> for a MultiOption field. Idempotent: selecting an
    /// already-selected option is a no-op.
    /// </summary>
    Task<Result<WorkItemField>> AddMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct);

    /// <summary>
    /// Deselects <paramref name="optionId"/> for a MultiOption field. Idempotent: removing an
    /// option that isn't selected is a no-op.
    /// </summary>
    Task<Result> RemoveMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct);

    /// <summary>
    /// Clears a non-MultiOption field's value. Idempotent.
    /// </summary>
    Task<Result> DeleteFieldValue(Guid workItemId, Guid fieldId, CancellationToken ct);
}
