using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class WorkItemRevisionMapper
{
    extension(WorkItemRevisionEntity entity)
    {
        public WorkItemRevision ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                WorkItemId = entity.WorkItemId,
                ChangedById = entity.ChangedById,
                Kind = entity.Kind,
            };
    }

    extension(WorkItemRevision coreModel)
    {
        public WorkItemRevisionEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                WorkItemId = coreModel.WorkItemId,
                ChangedById = coreModel.ChangedById,
                Kind = coreModel.Kind,
            };
    }
}
