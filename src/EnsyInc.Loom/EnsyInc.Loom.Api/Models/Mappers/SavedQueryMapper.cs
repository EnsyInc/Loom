using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class SavedQueryMapper
{
    extension(SavedQuery coreModel)
    {
        public GetSavedQueryResponse ToPublicModel(Guid callerId)
            => new(
                Id: coreModel.Id,
                OwnerId: coreModel.OwnerId,
                Name: coreModel.Name,
                ProjectId: coreModel.ProjectId,
                IsShared: coreModel.IsShared,
                IsMine: coreModel.OwnerId == callerId,
                Filter: coreModel.Filter.ToPublicModel(),
                Sort: coreModel.Sort?.ToPublicModel(),
                CreatedAt: coreModel.CreatedAt,
                UpdatedAt: coreModel.UpdatedAt);
    }

    extension(WorkItemFilter coreModel)
    {
        // Flags that are off are left out (null), the same as a request that doesn't set them.
        public WorkItemFilterRequest ToPublicModel()
            => new(
                ProjectIds: coreModel.ProjectIds,
                TypeIds: coreModel.TypeIds,
                StatusIds: coreModel.StatusIds,
                StatusCategories: coreModel.StatusCategories,
                Assignee: coreModel.Assignee is { } a
                    ? new AssigneeFilterRequest(a.UserIds, a.Me ? true : null, a.Unassigned ? true : null)
                    : null,
                Sprint: coreModel.Sprint is { } s
                    ? new SprintFilterRequest(s.SprintIds, s.Active ? true : null, s.Backlog ? true : null)
                    : null,
                ParentIds: coreModel.ParentIds,
                Fields: coreModel.Fields?.Select(f => new FieldConditionRequest(f.FieldId, f.Op, f.Values)).ToList());
    }

    extension(WorkItemSort coreModel)
    {
        public WorkItemSortRequest ToPublicModel()
            => new(coreModel.By, coreModel.FieldId, coreModel.Direction);
    }

    extension(SaveQueryRequest publicModel)
    {
        public SavedQuery ToCoreModel(Guid ownerId)
            => new()
            {
                OwnerId = ownerId,
                Name = publicModel.Name,
                ProjectId = publicModel.ProjectId,
                IsShared = publicModel.IsShared,
                Filter = publicModel.Filter.ToCoreModel(),
                Sort = publicModel.Sort?.ToCoreModel(),
            };
    }
}
