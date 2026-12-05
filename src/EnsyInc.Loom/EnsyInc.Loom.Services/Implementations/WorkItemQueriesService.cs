using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Queries;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class WorkItemQueriesService(
    IWorkItemQueryRepo queryRepo,
    ITplWorkItemFieldRepo fieldRepo,
    ITplWorkItemFieldOptionRepo optionRepo,
    IUserRepo userRepo,
    ProjectAccess projectAccess) : IWorkItemQueriesService
{
    public async Task<Result> ValidateQuery(WorkItemFilter filter, WorkItemSort? sort, CancellationToken ct)
    {
        // The caller only matters for resolving "me", which can't make a condition invalid.
        var validation = await Validate(filter, sort, Guid.Empty, ct);
        if (validation.HasError)
        {
            return Result.FromError(validation.Error);
        }

        return validation.Data.Issues.Count > 0
            ? Result.FromError(new WorkItemQueryInvalidError(ToErrors(validation.Data.Issues)))
            : Result.Ok();
    }

    public async Task<Result<WorkItemQueryPage>> RunQuery(
        WorkItemFilter filter,
        WorkItemSort? sort,
        Guid? scopeProjectId,
        Caller caller,
        QueryPaging paging,
        InvalidConditionHandling handling,
        CancellationToken ct)
    {
        var validation = await Validate(filter, sort, caller.UserId, ct);
        if (validation.HasError)
        {
            return Result.FromError<WorkItemQueryPage>(validation.Error);
        }

        var issues = validation.Data.Issues;
        if (handling == InvalidConditionHandling.Reject && issues.Count > 0)
        {
            return Result.FromError<WorkItemQueryPage>(new WorkItemQueryInvalidError(ToErrors(issues)));
        }

        var visibility = await projectAccess.GetVisibleProjects(caller, ct);
        if (visibility.HasError)
        {
            return Result.FromError<WorkItemQueryPage>(visibility.Error);
        }

        var query = new ResolvedWorkItemQuery
        {
            ScopeProjectId = scopeProjectId,
            VisibleProjectIds = visibility.Data.IsUnrestricted ? null : visibility.Data.ProjectIds,
            ProjectIds = filter.ProjectIds,
            TypeIds = filter.TypeIds,
            StatusIds = filter.StatusIds,
            StatusCategories = filter.StatusCategories,
            Assignee = filter.Assignee is { } assignee ? ResolveAssignee(assignee, caller.UserId) : null,
            Sprint = filter.Sprint is { } sprint ? new ResolvedSprintFilter(sprint.SprintIds ?? [], sprint.Active, sprint.Backlog) : null,
            ParentIds = filter.ParentIds,
            FieldPredicates = validation.Data.FieldPredicates,
            Sort = validation.Data.Sort,
        };

        var result = await queryRepo.Query(query, paging.Offset, paging.Limit, ct);
        if (result.HasError)
        {
            return Result.FromError<WorkItemQueryPage>(new UnexpectedError());
        }

        var items = result.Data.Items.Select(e => e.ToCoreModel()).ToList();
        var warnings = issues.Select(ToWarning).ToList();

        return Result.Ok(new WorkItemQueryPage(items, result.Data.Total, warnings));
    }

    // Loads, once, the definitions the conditions and sort reference (fields, their options, and the
    // users named in User-field conditions), then validates against them.
    private async Task<Result<WorkItemFilterValidation>> Validate(WorkItemFilter filter, WorkItemSort? sort, Guid callerId, CancellationToken ct)
    {
        var conditions = filter.Fields ?? [];
        var fieldIds = conditions
            .Select(c => (Guid?)c.FieldId)
            .Append(sort?.FieldId)
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var definitions = new Dictionary<Guid, FilterFieldDefinition>();
        if (fieldIds.Count > 0)
        {
            var fieldsResult = await fieldRepo.GetManyByExpression(f => fieldIds.Contains(f.Id), ct);
            if (fieldsResult.HasError)
            {
                return Result.FromError<WorkItemFilterValidation>(new UnexpectedError());
            }

            var optionsResult = await optionRepo.GetManyByExpression(o => fieldIds.Contains(o.FieldId), ct);
            if (optionsResult.HasError)
            {
                return Result.FromError<WorkItemFilterValidation>(new UnexpectedError());
            }

            var optionsByField = optionsResult.Data.Select(o => o.ToCoreModel()).ToLookup(o => o.FieldId);
            foreach (var field in fieldsResult.Data.Select(f => f.ToCoreModel()))
            {
                definitions[field.Id] = new FilterFieldDefinition(field, optionsByField[field.Id].ToList());
            }
        }

        var userIds = conditions
            .Where(c => definitions.TryGetValue(c.FieldId, out var d) && d.Field.DataType == WorkItemFieldDataType.User)
            .SelectMany(c => c.Values)
            .Select(v => Guid.TryParse(v, out var id) ? id : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var existingUserIds = new HashSet<Guid>();
        if (userIds.Count > 0)
        {
            var usersResult = await userRepo.GetManyByExpression(u => userIds.Contains(u.Id), ct);
            if (usersResult.HasError)
            {
                return Result.FromError<WorkItemFilterValidation>(new UnexpectedError());
            }

            existingUserIds.UnionWith(usersResult.Data.Select(u => u.Id));
        }

        return Result.Ok(WorkItemFilterValidator.Validate(filter, sort, definitions, existingUserIds, callerId));
    }

    private static ResolvedAssigneeFilter ResolveAssignee(WorkItemAssigneeFilter assignee, Guid callerId)
    {
        var userIds = new List<Guid>(assignee.UserIds ?? []);
        if (assignee.Me)
        {
            userIds.Add(callerId);
        }

        return new ResolvedAssigneeFilter(userIds, assignee.Unassigned);
    }

    private static Dictionary<string, string> ToErrors(IEnumerable<WorkItemQueryIssue> issues)
        => issues
            .GroupBy(i => i.Key)
            .ToDictionary(g => g.Key, g => string.Join(" ", g.Select(i => i.Message)));

    private static string ToWarning(WorkItemQueryIssue issue)
        => issue.IsSort
            ? $"{issue.Key}: {issue.Message} The default order is used instead."
            : $"{issue.Key}: {issue.Message} The condition matches nothing.";
}
