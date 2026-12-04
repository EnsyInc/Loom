using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class WorkItemMapper
{
    extension(WorkItem coreModel)
    {
        /// <summary>Maps to the public model. <paramref name="projectKey"/> is the item's project's
        /// <see cref="Project.Key"/>, used to compute the readable <c>{Key}-{Number}</c> key.</summary>
        public GetWorkItemResponse ToPublicModel(string projectKey)
            => new(
                Id: coreModel.Id,
                Key: $"{projectKey}-{coreModel.Number}",
                ProjectId: coreModel.ProjectId,
                TypeId: coreModel.TypeId,
                StatusId: coreModel.StatusId,
                ParentId: coreModel.ParentId,
                AssignedToId: coreModel.AssignedToId,
                SprintId: coreModel.SprintId,
                CreatedById: coreModel.CreatedById,
                Number: coreModel.Number,
                Title: coreModel.Title,
                Description: coreModel.Description,
                Points: coreModel.Points,
                CreatedAt: coreModel.CreatedAt,
                UpdatedAt: coreModel.UpdatedAt);
    }

    extension(CreateWorkItemRequest publicModel)
    {
        // StatusId and Number are placeholders: WorkItemsService.CreateWorkItem always overwrites
        // them (initial status of the type, and the next atomically-assigned project number).
        public WorkItem ToCoreModel(Guid createdById)
            => new()
            {
                ProjectId = publicModel.ProjectId,
                TypeId = publicModel.TypeId,
                StatusId = Guid.Empty,
                ParentId = publicModel.ParentId,
                AssignedToId = publicModel.AssignedToId,
                CreatedById = createdById,
                Number = 0,
                Title = publicModel.Title,
                Description = publicModel.Description,
                Points = publicModel.Points,
            };

        public IEnumerable<WorkItemField> ToFieldValues()
            => publicModel.FieldValues?.Select(f => f.ToCoreModel()) ?? [];
    }

    extension(WorkItemFieldValueRequest publicModel)
    {
        // WorkItemId is a placeholder: WorkItemsService.CreateWorkItem fills it in once the work
        // item itself has been inserted and its id is known.
        public WorkItemField ToCoreModel()
            => new()
            {
                WorkItemId = Guid.Empty,
                FieldId = publicModel.FieldId,
                ValueText = publicModel.ValueText,
                ValueNumber = publicModel.ValueNumber,
                ValueDate = publicModel.ValueDate,
                ValueBool = publicModel.ValueBool,
                ValueOptionId = publicModel.ValueOptionId,
                ValueUserId = publicModel.ValueUserId,
            };
    }
}
