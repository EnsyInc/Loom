namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// A <see cref="WorkItemRel"/> as seen from one of the two items it connects: which item is on the
/// other end, and the label that reads correctly from this side.
/// </summary>
public sealed record WorkItemLink(WorkItemRel Rel, WorkItemRelType Type, Guid ViewedFromId)
{
    public bool IsOutgoing => Rel.SourceId == ViewedFromId;

    public Guid RelatedWorkItemId => IsOutgoing ? Rel.TargetId : Rel.SourceId;

    /// <summary>
    /// <see cref="WorkItemRelType.Name"/> from the source side, <see cref="WorkItemRelType.InverseName"/>
    /// from the target side. Symmetric types read the same from both.
    /// </summary>
    public string Label => IsOutgoing || Type.InverseName is null ? Type.Name : Type.InverseName;
}
