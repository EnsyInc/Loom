namespace EnsyInc.Loom.Core.Models;

public enum SprintState
{
    /// <summary>
    /// The sprint has not started yet. Work items can be planned into it.
    /// </summary>
    Planned = 0,

    /// <summary>
    /// The sprint is underway. A project has at most one active sprint.
    /// </summary>
    Active = 1,

    /// <summary>
    /// The sprint has ended. It can no longer be edited, deleted, or moved into.
    /// </summary>
    Closed = 2,
}
