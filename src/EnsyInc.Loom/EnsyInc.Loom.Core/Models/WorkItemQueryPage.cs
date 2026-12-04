namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// One page of a work item query's results.
/// </summary>
/// <param name="Items">The page's items, in query order.</param>
/// <param name="Total">How many items match the query across all pages.</param>
/// <param name="Warnings">Why some conditions matched nothing (or the sort was ignored), if any.</param>
public sealed record WorkItemQueryPage(IReadOnlyList<WorkItem> Items, int Total, IReadOnlyList<string> Warnings);
