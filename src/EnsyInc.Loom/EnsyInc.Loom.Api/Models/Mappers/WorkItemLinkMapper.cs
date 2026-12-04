using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

internal static class WorkItemLinkMapper
{
    extension(WorkItemLink coreModel)
    {
        public GetWorkItemLinkResponse ToPublicModel()
            => new(
                Id: coreModel.Rel.Id,
                RelationshipTypeId: coreModel.Type.Id,
                Label: coreModel.Label,
                RelatedWorkItemId: coreModel.RelatedWorkItemId,
                IsOutgoing: coreModel.IsOutgoing,
                CreatedAt: coreModel.Rel.CreatedAt);
    }
}
