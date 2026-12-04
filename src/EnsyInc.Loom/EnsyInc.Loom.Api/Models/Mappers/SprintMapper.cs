using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class SprintMapper
{
    extension(Sprint coreModel)
    {
        public GetSprintResponse ToPublicModel()
            => new(
                Id: coreModel.Id,
                ProjectId: coreModel.ProjectId,
                Name: coreModel.Name,
                StartDate: coreModel.StartDate,
                EndDate: coreModel.EndDate,
                Capacity: coreModel.Capacity,
                State: coreModel.State,
                StartedAt: coreModel.StartedAt,
                ClosedAt: coreModel.ClosedAt,
                CreatedAt: coreModel.CreatedAt,
                UpdatedAt: coreModel.UpdatedAt);
    }

    extension(SprintCloseResult coreModel)
    {
        public CloseSprintResponse ToPublicModel()
            => new(
                Sprint: coreModel.Sprint.ToPublicModel(),
                CarriedOverToSprintId: coreModel.CarriedOverToSprintId,
                CompletedItemIds: coreModel.CompletedItemIds,
                CarriedOverItemIds: coreModel.CarriedOverItemIds,
                ReturnedToBacklogItemIds: coreModel.ReturnedToBacklogItemIds);
    }

    extension(SprintItem coreModel)
    {
        public GetSprintItemResponse ToPublicModel()
            => new(
                WorkItemId: coreModel.Item.Id,
                Key: coreModel.ItemKey,
                Title: coreModel.Item.Title,
                StatusId: coreModel.Item.StatusId,
                Points: coreModel.Item.Points,
                JoinedAt: coreModel.Stint.JoinedAt,
                LeftAt: coreModel.Stint.LeftAt,
                ExitReason: coreModel.Stint.ExitReason,
                CarriedOverFromSprintId: coreModel.Stint.CarriedOverFromSprintId,
                IsCurrent: coreModel.Stint.LeftAt is null);
    }

    extension(WorkItemSprintStint coreModel)
    {
        public GetWorkItemSprintResponse ToPublicModel()
            => new(
                SprintId: coreModel.Stint.SprintId,
                SprintName: coreModel.SprintName,
                JoinedAt: coreModel.Stint.JoinedAt,
                LeftAt: coreModel.Stint.LeftAt,
                ExitReason: coreModel.Stint.ExitReason,
                CarriedOverFromSprintId: coreModel.Stint.CarriedOverFromSprintId);
    }

    extension(SprintBurndown coreModel)
    {
        public GetSprintBurndownResponse ToPublicModel()
            => new(
                SprintId: coreModel.SprintId,
                Capacity: coreModel.Capacity,
                Days: coreModel.Days.Select(d => new GetSprintBurndownDayResponse(
                    Date: d.Date,
                    ScopePoints: d.ScopePoints,
                    CompletedPoints: d.CompletedPoints,
                    RemainingPoints: d.RemainingPoints,
                    ScopeItems: d.ScopeItems,
                    CompletedItems: d.CompletedItems)));
    }

    extension(CreateSprintRequest publicModel)
    {
        public Sprint ToCoreModel(Guid projectId)
            => new()
            {
                ProjectId = projectId,
                Name = publicModel.Name,
                StartDate = publicModel.StartDate,
                EndDate = publicModel.EndDate,
                Capacity = publicModel.Capacity,
                State = SprintState.Planned,
            };
    }
}
