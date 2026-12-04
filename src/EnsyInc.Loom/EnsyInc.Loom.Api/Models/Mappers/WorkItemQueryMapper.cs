using System.Diagnostics.CodeAnalysis;

using EnsyInc.Loom.Core.Models;

namespace EnsyInc.Loom.Api.Models.Mappers;

[SuppressMessage("Naming", "CA1708:Identifiers should differ by more than case", Justification = "The compiler emits a member literally named 'extension' for each C# extension block; there's no way to rename a compiler-synthesized symbol.")]
internal static class WorkItemQueryMapper
{
    extension(WorkItemFilterRequest? publicModel)
    {
        /// <summary>Maps to the core filter; a null request is the empty filter (matches everything).</summary>
        public WorkItemFilter ToCoreModel()
            => publicModel is null
                ? new WorkItemFilter()
                : new WorkItemFilter
                {
                    ProjectIds = publicModel.ProjectIds?.ToList(),
                    TypeIds = publicModel.TypeIds?.ToList(),
                    StatusIds = publicModel.StatusIds?.ToList(),
                    StatusCategories = publicModel.StatusCategories?.ToList(),
                    Assignee = publicModel.Assignee is { } a
                        ? new WorkItemAssigneeFilter(a.UserIds?.ToList(), a.Me == true, a.Unassigned == true)
                        : null,
                    Sprint = publicModel.Sprint is { } s
                        ? new WorkItemSprintFilter(s.SprintIds?.ToList(), s.Active == true, s.Backlog == true)
                        : null,
                    ParentIds = publicModel.ParentIds?.ToList(),
                    Fields = publicModel.Fields?
                        .Select(f => new WorkItemFieldCondition(f.FieldId, f.Op, f.Values?.ToList() ?? []))
                        .ToList(),
                };
    }

    extension(WorkItemSortRequest publicModel)
    {
        public WorkItemSort ToCoreModel()
            => new(publicModel.By, publicModel.FieldId, publicModel.Direction ?? SortDirection.Asc);
    }
}
