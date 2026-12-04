namespace EnsyInc.Loom.Core.Models;

public enum WorkItemRevisionProperty
{
    /// <summary>
    /// The item's title.
    /// </summary>
    Title = 0,

    /// <summary>
    /// The item's description.
    /// </summary>
    Description = 1,

    /// <summary>
    /// The item's story points.
    /// </summary>
    Points = 2,

    /// <summary>
    /// The user the item is assigned to.
    /// </summary>
    AssignedTo = 3,

    /// <summary>
    /// The item's status.
    /// </summary>
    Status = 4,

    /// <summary>
    /// The item's parent.
    /// </summary>
    Parent = 5,

    /// <summary>
    /// A custom field value. The change's field id says which field.
    /// </summary>
    Field = 6,

    /// <summary>
    /// A link to another work item. The change's relationship type id says which type.
    /// </summary>
    Link = 7,

    /// <summary>
    /// The sprint the item is in. A null value means the backlog.
    /// </summary>
    Sprint = 8,
}
