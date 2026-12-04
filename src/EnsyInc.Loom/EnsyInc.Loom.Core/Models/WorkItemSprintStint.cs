namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// One stint of a work item in a sprint, as seen from the item: which sprint, and the stint's span.
/// </summary>
/// <param name="Stint">The membership row.</param>
/// <param name="SprintName">The sprint's current name.</param>
public sealed record WorkItemSprintStint(SprintWorkItem Stint, string SprintName);
