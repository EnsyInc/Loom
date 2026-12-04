using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class ProjectMemberMapper
{
    extension(ProjectMemberEntity entity)
    {
        public ProjectMember ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                ProjectId = entity.ProjectId,
                UserId = entity.UserId,
                Role = entity.Role,
            };
    }

    extension(ProjectMember coreModel)
    {
        public ProjectMemberEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                ProjectId = coreModel.ProjectId,
                UserId = coreModel.UserId,
                Role = coreModel.Role,
            };
    }
}
