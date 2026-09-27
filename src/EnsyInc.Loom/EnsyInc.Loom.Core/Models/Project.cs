namespace EnsyInc.Loom.Core.Models;

public sealed record Project : BaseModel
{
    public required string Name { get; init; }

    /// <summary>
    /// Short, unique prefix for the project's work item keys
    /// Immutable after creation.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// The number to assign to the next <see cref="WorkItem"/> created in
    /// this project. Read and incremented atomically with the insert.
    /// </summary>
    public required int NextItemNumber { get; init; }
}
