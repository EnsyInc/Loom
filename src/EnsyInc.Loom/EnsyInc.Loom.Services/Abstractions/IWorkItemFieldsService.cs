using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <remarks>
/// Every mutating method takes the acting user's id (<c>actorId</c>) and records any actual change
/// in the work item's history in the same transaction as the mutation itself.
/// </remarks>
public interface IWorkItemFieldsService
{
    Task<Result<IEnumerable<WorkItemField>>> ListFieldValues(Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Upserts the value of a non-<see cref="WorkItemFieldDataType.MultiOption"/> field. Use
    /// <see cref="AddMultiOptionValue"/>/<see cref="RemoveMultiOptionValue"/> for MultiOption fields,
    /// which store one row per selected option rather than one row per field.
    /// </summary>
    Task<Result<WorkItemField>> SetFieldValue(WorkItemField value, Guid actorId, CancellationToken ct);

    /// <summary>
    /// Selects <paramref name="optionId"/> for a MultiOption field. Idempotent: selecting an
    /// already-selected option is a no-op.
    /// </summary>
    Task<Result<WorkItemField>> AddMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, Guid actorId, CancellationToken ct);

    /// <summary>
    /// Deselects <paramref name="optionId"/> for a MultiOption field. Idempotent: removing an
    /// option that isn't selected is a no-op.
    /// </summary>
    Task<Result> RemoveMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, Guid actorId, CancellationToken ct);

    /// <summary>
    /// Clears a non-MultiOption field's value. Idempotent.
    /// </summary>
    Task<Result> DeleteFieldValue(Guid workItemId, Guid fieldId, Guid actorId, CancellationToken ct);
}
