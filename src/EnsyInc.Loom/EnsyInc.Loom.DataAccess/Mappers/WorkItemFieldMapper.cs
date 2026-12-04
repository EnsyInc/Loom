using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Models;

namespace EnsyInc.Loom.DataAccess.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
public static class WorkItemFieldMapper
{
    extension(WorkItemFieldEntity entity)
    {
        public WorkItemField ToCoreModel()
            => new()
            {
                Id = entity.Id,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                DeletedAt = entity.DeletedAt,
                WorkItemId = entity.WorkItemId,
                FieldId = entity.FieldId,
                ValueText = entity.ValueText,
                ValueNumber = entity.ValueNumber,
                ValueDate = entity.ValueDate,
                ValueBool = entity.ValueBool,
                ValueOptionId = entity.ValueOptionId,
                ValueUserId = entity.ValueUserId,
            };
    }

    extension(WorkItemField coreModel)
    {
        public WorkItemFieldEntity ToEntityModel()
            => new()
            {
                Id = coreModel.Id,
                CreatedAt = coreModel.CreatedAt,
                UpdatedAt = coreModel.UpdatedAt,
                DeletedAt = coreModel.DeletedAt,
                WorkItemId = coreModel.WorkItemId,
                FieldId = coreModel.FieldId,
                ValueText = coreModel.ValueText,
                ValueNumber = coreModel.ValueNumber,
                ValueDate = coreModel.ValueDate,
                ValueBool = coreModel.ValueBool,
                ValueOptionId = coreModel.ValueOptionId,
                ValueUserId = coreModel.ValueUserId,
            };
    }
}
