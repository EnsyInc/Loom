using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class WorkItemRelTypeMapper
{
    extension(WorkItemRelType coreModel)
    {
        public GetRelationshipTypeResponse ToPublicModel()
            => new(
                Id: coreModel.Id,
                Name: coreModel.Name,
                InverseName: coreModel.InverseName,
                IsSymmetric: coreModel.IsSymmetric,
                CreatedAt: coreModel.CreatedAt,
                UpdatedAt: coreModel.UpdatedAt);
    }

    extension(CreateRelationshipTypeRequest publicModel)
    {
        public WorkItemRelType ToCoreModel()
            => new()
            {
                Name = publicModel.Name,
                InverseName = publicModel.InverseName,
            };
    }

    extension(UpdateRelationshipTypeRequest publicModel)
    {
        public WorkItemRelType ToCoreModel(Guid id)
            => new()
            {
                Id = id,
                Name = publicModel.Name,
                InverseName = publicModel.InverseName,
            };
    }
}
