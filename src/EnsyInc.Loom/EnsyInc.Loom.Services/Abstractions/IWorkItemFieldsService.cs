using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <remarks>
/// Every method takes the <see cref="Caller"/>. Listing values needs any role in the item's project and changing
/// them needs Contributor; an item in a project the caller can't see fails with
/// <see cref="Core.Errors.WorkItemNotFoundError"/>, a role too low with <see cref="Core.Errors.ForbiddenError"/>.
/// Every mutating method records any actual change in the work item's history, as made by the caller, in the
/// same transaction as the mutation itself.
/// </remarks>
public interface IWorkItemFieldsService
{
    Task<Result<IEnumerable<WorkItemField>>> ListFieldValues(Caller caller, Guid workItemId, CancellationToken ct);

    /// <summary>
    /// Upserts the value of a non-<see cref="WorkItemFieldDataType.MultiOption"/> field. Use
    /// <see cref="AddMultiOptionValue"/>/<see cref="RemoveMultiOptionValue"/> for MultiOption fields,
    /// which store one row per selected option rather than one row per field.
    /// </summary>
    Task<Result<WorkItemField>> SetFieldValue(Caller caller, WorkItemField value, CancellationToken ct);

    /// <summary>
    /// Selects <paramref name="optionId"/> for a MultiOption field. Idempotent: selecting an
    /// already-selected option is a no-op.
    /// </summary>
    Task<Result<WorkItemField>> AddMultiOptionValue(Caller caller, Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct);

    /// <summary>
    /// Deselects <paramref name="optionId"/> for a MultiOption field. Idempotent: removing an
    /// option that isn't selected is a no-op.
    /// </summary>
    Task<Result> RemoveMultiOptionValue(Caller caller, Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct);

    /// <summary>
    /// Clears a non-MultiOption field's value. Idempotent.
    /// </summary>
    Task<Result> DeleteFieldValue(Caller caller, Guid workItemId, Guid fieldId, CancellationToken ct);
}
