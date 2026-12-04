using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class SprintWorkItemMapper
{
    extension(SprintWorkItemEntity entity)
    {
        public SprintWorkItem ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                SprintId = entity.SprintId,
                WorkItemId = entity.WorkItemId,
                JoinedAt = entity.JoinedAt,
                LeftAt = entity.LeftAt,
                ExitReason = entity.ExitReason,
                CarriedOverFromSprintId = entity.CarriedOverFromSprintId,
            };
    }

    extension(SprintWorkItem coreModel)
    {
        public SprintWorkItemEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                SprintId = coreModel.SprintId,
                WorkItemId = coreModel.WorkItemId,
                JoinedAt = coreModel.JoinedAt,
                LeftAt = coreModel.LeftAt,
                ExitReason = coreModel.ExitReason,
                CarriedOverFromSprintId = coreModel.CarriedOverFromSprintId,
            };
    }
}
