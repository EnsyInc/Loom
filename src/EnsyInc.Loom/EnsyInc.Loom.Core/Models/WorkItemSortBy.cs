namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// The key a work item query is sorted by. Ties are always broken by project key, then item number.
/// </summary>
public enum WorkItemSortBy
{
    /// <summary>
    /// The item's number within its project.
    /// </summary>
    Number = 0,

    /// <summary>
    /// The item's title.
    /// </summary>
    Title = 1,

    /// <summary>
    /// The item's points. Items without points sort last.
    /// </summary>
    Points = 2,

    /// <summary>
    /// When the item was created.
    /// </summary>
    CreatedAt = 3,

    /// <summary>
    /// When the item was last updated.
    /// </summary>
    UpdatedAt = 4,

    /// <summary>
    /// The item's status: by its category, then its name.
    /// </summary>
    Status = 5,

    /// <summary>
    /// The item's value of a custom field. Items without a value sort last.
    /// </summary>
    Field = 6,
}
