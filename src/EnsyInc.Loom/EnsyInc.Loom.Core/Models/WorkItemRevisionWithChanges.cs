namespace EnsyInc.Loom.Core.Models;

/// <summary>A <see cref="WorkItemRevision"/> together with the property changes it recorded.</summary>
public sealed record WorkItemRevisionWithChanges(WorkItemRevision Revision, IReadOnlyList<WorkItemRevisionChange> Changes);
