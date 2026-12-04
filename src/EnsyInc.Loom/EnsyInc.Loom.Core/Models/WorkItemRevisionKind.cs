namespace EnsyInc.Loom.Core.Models;

public enum WorkItemRevisionKind
{
    /// <summary>
    /// The work item was created. The revision's changes hold its initial values.
    /// </summary>
    Created = 0,

    /// <summary>
    /// One or more of the work item's values changed.
    /// </summary>
    Updated = 1,

    /// <summary>
    /// The work item was deleted. The revision has no changes.
    /// </summary>
    Deleted = 2,
}
