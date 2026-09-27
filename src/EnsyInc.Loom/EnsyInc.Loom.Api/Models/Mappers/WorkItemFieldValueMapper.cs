using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class WorkItemFieldValueMapper
{
    extension(WorkItemField coreModel)
    {
        public GetWorkItemFieldValueResponse ToPublicModel()
            => new(
                Id: coreModel.Id,
                WorkItemId: coreModel.WorkItemId,
                FieldId: coreModel.FieldId,
                ValueText: coreModel.ValueText,
                ValueNumber: coreModel.ValueNumber,
                ValueDate: coreModel.ValueDate,
                ValueBool: coreModel.ValueBool,
                ValueOptionId: coreModel.ValueOptionId,
                ValueUserId: coreModel.ValueUserId,
                CreatedAt: coreModel.CreatedAt,
                UpdatedAt: coreModel.UpdatedAt);
    }

    extension(SetWorkItemFieldValueRequest publicModel)
    {
        public WorkItemField ToCoreModel(Guid workItemId, Guid fieldId)
            => new()
            {
                WorkItemId = workItemId,
                FieldId = fieldId,
                ValueText = publicModel.ValueText,
                ValueNumber = publicModel.ValueNumber,
                ValueDate = publicModel.ValueDate,
                ValueBool = publicModel.ValueBool,
                ValueOptionId = publicModel.ValueOptionId,
                ValueUserId = publicModel.ValueUserId,
            };
    }
}
