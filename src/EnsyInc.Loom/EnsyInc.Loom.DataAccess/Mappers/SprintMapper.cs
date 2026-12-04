using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class SprintMapper
{
    extension(SprintEntity entity)
    {
        public Sprint ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                ProjectId = entity.ProjectId,
                Name = entity.Name,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                Capacity = entity.Capacity,
                State = entity.State,
                StartedAt = entity.StartedAt,
                ClosedAt = entity.ClosedAt,
            };
    }

    extension(Sprint coreModel)
    {
        public SprintEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                ProjectId = coreModel.ProjectId,
                Name = coreModel.Name,
                StartDate = coreModel.StartDate,
                EndDate = coreModel.EndDate,
                Capacity = coreModel.Capacity,
                State = coreModel.State,
                StartedAt = coreModel.StartedAt,
                ClosedAt = coreModel.ClosedAt,
            };
    }
}
