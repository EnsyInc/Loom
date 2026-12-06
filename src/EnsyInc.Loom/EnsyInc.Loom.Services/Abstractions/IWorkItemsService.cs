using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <remarks>
/// Every method takes the <see cref="Caller"/>. Reading an item needs any role in its project and changing one
/// needs Contributor; an item in a project the caller can't see fails with
/// <see cref="Core.Errors.WorkItemNotFoundError"/>, a role too low with <see cref="Core.Errors.ForbiddenError"/>.
/// Every mutating method records the change in the item's history, as made by the caller, in the same
/// transaction as the mutation itself.
/// </remarks>
public interface IWorkItemsService
{
    /// <summary>
    /// Lists work items, in the projects the caller can see, matching every supplied filter.
    /// <paramref name="sprintId"/> matches items currently in that sprint; <paramref name="backlog"/> true
    /// matches items in no sprint, false items in any sprint.
    /// </summary>
    Task<Result<IEnumerable<WorkItem>>> ListWorkItems(Caller caller, Guid? projectId, Guid? statusId, Guid? assignedToId, Guid? typeId, Guid? sprintId, bool? backlog, CancellationToken ct);

    Task<Result<WorkItem>> GetWorkItem(Caller caller, Guid id, CancellationToken ct);

    /// <summary>
    /// Creates a work item, assigning its number and initial status. <paramref name="fieldValues"/>
    /// are validated and inserted in the same transaction; every required field of the item's type
    /// must have a value among them.
    /// </summary>
    Task<Result<WorkItem>> CreateWorkItem(Caller caller, WorkItem item, IEnumerable<WorkItemField> fieldValues, CancellationToken ct);

    /// <summary>
    /// Updates <see cref="WorkItem.Title"/>, <see cref="WorkItem.Description"/>,
    /// <see cref="WorkItem.Points"/> and <see cref="WorkItem.AssignedToId"/>. Status and parent
    /// changes go through <see cref="TransitionStatus"/> and <see cref="SetParent"/>. Only the
    /// properties that actually change are recorded; an update that changes nothing records nothing.
    /// </summary>
    Task<Result<WorkItem>> UpdateWorkItem(Caller caller, Guid id, string title, string? description, decimal? points, Guid? assignedToId, CancellationToken ct);

    Task<Result<WorkItem>> TransitionStatus(Caller caller, Guid id, Guid newStatusId, CancellationToken ct);

    /// <summary>
    /// Sets the item's parent, or clears it (top-level) when <paramref name="parentId"/> is null.
    /// </summary>
    Task<Result<WorkItem>> SetParent(Caller caller, Guid id, Guid? parentId, CancellationToken ct);

    /// <summary>
    /// Moves the item into a sprint of its own project, or to the backlog when <paramref name="sprintId"/>
    /// is null. Ends the item's open stint in its previous sprint (as removed) and opens one in the new
    /// sprint. A closed sprint can't be moved into. Moving to the sprint it is already in changes nothing.
    /// </summary>
    Task<Result<WorkItem>> SetSprint(Caller caller, Guid id, Guid? sprintId, CancellationToken ct);

    /// <summary>
    /// Soft-deletes the item. Any direct children (<see cref="WorkItem.ParentId"/> pointing to it)
    /// are orphaned - their <c>ParentId</c> is cleared rather than being deleted or blocking this call.
    /// The item's links are removed too, and each orphaned child and linked item records the change.
    /// Its open stint in a sprint, if any, ends (as item deleted).
    /// </summary>
    Task<Result> SoftDeleteWorkItem(Caller caller, Guid id, CancellationToken ct);
}
