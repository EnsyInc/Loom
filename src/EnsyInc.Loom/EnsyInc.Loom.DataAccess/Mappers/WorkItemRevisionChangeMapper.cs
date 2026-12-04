using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class WorkItemRevisionChangeMapper
{
    extension(WorkItemRevisionChangeEntity entity)
    {
        public WorkItemRevisionChange ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                RevisionId = entity.RevisionId,
                Property = entity.Property,
                FieldId = entity.FieldId,
                RelTypeId = entity.RelTypeId,
                OldRefId = entity.OldRefId,
                NewRefId = entity.NewRefId,
                OldValue = entity.OldValue,
                NewValue = entity.NewValue,
            };
    }

    extension(WorkItemRevisionChange coreModel)
    {
        public WorkItemRevisionChangeEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                RevisionId = coreModel.RevisionId,
                Property = coreModel.Property,
                FieldId = coreModel.FieldId,
                RelTypeId = coreModel.RelTypeId,
                OldRefId = coreModel.OldRefId,
                NewRefId = coreModel.NewRefId,
                OldValue = coreModel.OldValue,
                NewValue = coreModel.NewValue,
            };
    }
}
