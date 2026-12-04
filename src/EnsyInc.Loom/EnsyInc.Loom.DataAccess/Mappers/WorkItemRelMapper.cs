using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class WorkItemRelMapper
{
    extension(WorkItemRelEntity entity)
    {
        public WorkItemRel ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                TypeId = entity.TypeId,
                SourceId = entity.SourceId,
                TargetId = entity.TargetId,
            };
    }

    extension(WorkItemRel coreModel)
    {
        public WorkItemRelEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                TypeId = coreModel.TypeId,
                SourceId = coreModel.SourceId,
                TargetId = coreModel.TargetId,
            };
    }
}
