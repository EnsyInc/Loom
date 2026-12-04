namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// Why a work item's stint in a sprint ended.
/// </summary>
public enum SprintExitReason
{
    /// <summary>
    /// The item was done when the sprint closed. It stays attached to the sprint.
    /// </summary>
    Completed = 0,

    /// <summary>
    /// The item was not done when the sprint closed and moved to the next planned sprint.
    /// </summary>
    CarriedOver = 1,

    /// <summary>
    /// The item was not done when the sprint closed and there was no planned sprint to move it to.
    /// </summary>
    ReturnedToBacklog = 2,

    /// <summary>
    /// The item was moved out of the sprint by hand.
    /// </summary>
    Removed = 3,

    /// <summary>
    /// The item was deleted while in the sprint.
    /// </summary>
    ItemDeleted = 4,
}
