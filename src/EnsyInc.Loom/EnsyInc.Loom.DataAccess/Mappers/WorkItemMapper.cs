using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class WorkItemMapper
{
    extension(WorkItemEntity entity)
    {
        public WorkItem ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                ProjectId = entity.ProjectId,
                TypeId = entity.TypeId,
                StatusId = entity.StatusId,
                ParentId = entity.ParentId,
                AssignedToId = entity.AssignedToId,
                SprintId = entity.SprintId,
                CreatedById = entity.CreatedById,
                Number = entity.Number,
                Title = entity.Title,
                Description = entity.Description,
                Points = entity.Points,
            };
    }

    extension(WorkItem coreModel)
    {
        public WorkItemEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                ProjectId = coreModel.ProjectId,
                TypeId = coreModel.TypeId,
                StatusId = coreModel.StatusId,
                ParentId = coreModel.ParentId,
                AssignedToId = coreModel.AssignedToId,
                SprintId = coreModel.SprintId,
                CreatedById = coreModel.CreatedById,
                Number = coreModel.Number,
                Title = coreModel.Title,
                Description = coreModel.Description,
                Points = coreModel.Points,
            };
    }
}
