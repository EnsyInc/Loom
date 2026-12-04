namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// One stint of a work item in a sprint, together with the item it belongs to.
/// </summary>
/// <param name="Stint">The membership row.</param>
/// <param name="Item">The work item, as it is now.</param>
/// <param name="ItemKey">The item's readable "{ProjectKey}-{Number}" key.</param>
public sealed record SprintItem(SprintWorkItem Stint, WorkItem Item, string ItemKey);
