using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class WorkItemHistoryMapper
{
    extension(WorkItemRevisionWithChanges coreModel)
    {
        public GetWorkItemRevisionResponse ToPublicModel()
            => new(
                Id: coreModel.Revision.Id,
                Kind: coreModel.Revision.Kind,
                ChangedById: coreModel.Revision.ChangedById,
                ChangedAt: coreModel.Revision.CreatedAt,
                Changes: coreModel.Changes.Select(c => c.ToPublicModel()));
    }

    extension(WorkItemRevisionChange coreModel)
    {
        public GetWorkItemRevisionChangeResponse ToPublicModel()
            => new(
                Property: coreModel.Property,
                FieldId: coreModel.FieldId,
                RelationshipTypeId: coreModel.RelTypeId,
                OldRefId: coreModel.OldRefId,
                NewRefId: coreModel.NewRefId,
                OldValue: coreModel.OldValue,
                NewValue: coreModel.NewValue);
    }
}
