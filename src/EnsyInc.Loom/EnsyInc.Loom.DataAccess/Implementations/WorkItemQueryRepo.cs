using System.Linq.Expressions;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.DataAccess.Queries;

using EnsyNet.Core.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

// The one place a ResolvedWorkItemQuery is translated to SQL. Every condition becomes a WHERE on
// WorkItems, mostly an EXISTS over the live rows of WorkItemFields (or statuses/sprints); the captured
// IQueryables below are inlined by EF as subqueries, so nothing is loaded into memory but the page.
internal sealed class WorkItemQueryRepo(LoomDbContext dbContext, ILogger<WorkItemQueryRepo> logger) : IWorkItemQueryRepo
{
    public async Task<Result<WorkItemQueryResult>> Query(ResolvedWorkItemQuery query, int offset, int limit, CancellationToken ct)
    {
        try
        {
            var filtered = ApplyFilter(query);
            var total = await filtered.CountAsync(ct);
            var items = await ApplySort(filtered, query.Sort)
                .Skip(offset)
                .Take(limit)
                .ToListAsync(ct);

            return Result.Ok(new WorkItemQueryResult(items, total));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to run a work item query.");
            return Result.FromError<WorkItemQueryResult>(new UnexpectedError());
        }
    }

    private IQueryable<WorkItemEntity> ApplyFilter(ResolvedWorkItemQuery query)
    {
        // Items of a deleted project are left live (deleting a project doesn't cascade to them) but count as gone.
        var liveProjects = dbContext.Projects.Where(p => p.DeletedAt == null);
        var items = dbContext.WorkItems.Where(w => w.DeletedAt == null && liveProjects.Any(p => p.Id == w.ProjectId));

        if (query.VisibleProjectIds is { } visibleProjectIds)
        {
            var ids = visibleProjectIds.ToList();
            items = items.Where(w => ids.Contains(w.ProjectId));
        }

        if (query.ScopeProjectId is { } scopeProjectId)
        {
            items = items.Where(w => w.ProjectId == scopeProjectId);
        }

        if (query.ProjectIds is { } projectIds)
        {
            var ids = projectIds.ToList();
            items = items.Where(w => ids.Contains(w.ProjectId));
        }

        if (query.TypeIds is { } typeIds)
        {
            var ids = typeIds.ToList();
            items = items.Where(w => ids.Contains(w.TypeId));
        }

        if (query.StatusIds is { } statusIds)
        {
            var ids = statusIds.ToList();
            items = items.Where(w => ids.Contains(w.StatusId));
        }

        if (query.StatusCategories is { } statusCategories)
        {
            var categories = statusCategories.ToList();
            var statuses = LiveStatuses().Where(s => categories.Contains(s.Category));
            items = items.Where(w => statuses.Any(s => s.Id == w.StatusId));
        }

        if (query.ParentIds is { } parentIds)
        {
            var ids = parentIds.Select(id => (Guid?)id).ToList();
            items = items.Where(w => ids.Contains(w.ParentId));
        }

        if (query.Assignee is { } assignee)
        {
            var ids = assignee.UserIds.Select(id => (Guid?)id).ToList();
            var unassigned = assignee.Unassigned;
            items = items.Where(w => ids.Contains(w.AssignedToId) || (unassigned && w.AssignedToId == null));
        }

        if (query.Sprint is { } sprint)
        {
            var ids = sprint.SprintIds.Select(id => (Guid?)id).ToList();
            var active = sprint.Active;
            var backlog = sprint.Backlog;
            var activeSprints = dbContext.Sprints.Where(s => s.DeletedAt == null && s.State == SprintState.Active);
            items = items.Where(w =>
                ids.Contains(w.SprintId) ||
                (backlog && w.SprintId == null) ||
                (active && activeSprints.Any(s => s.Id == w.SprintId && s.ProjectId == w.ProjectId)));
        }

        return query.FieldPredicates.Aggregate(items, ApplyFieldPredicate);
    }

    private IQueryable<WorkItemEntity> ApplyFieldPredicate(IQueryable<WorkItemEntity> items, FieldPredicate predicate)
    {
        switch (predicate)
        {
            case MatchNothingPredicate:
                return items.Where(_ => false);

            case IsEmptyPredicate p:
            {
                var values = LiveValues(p.FieldId);
                var typeId = p.TypeId;
                return items.Where(w => w.TypeId == typeId && !values.Any(v => v.WorkItemId == w.Id));
            }

            case OptionAllOfPredicate p:
                // One EXISTS per required option: the item must have a value row for each of them.
                foreach (var optionId in p.OptionIds.Distinct())
                {
                    var optionValues = LiveValues(p.FieldId).Where(v => v.ValueOptionId == optionId);
                    items = items.Where(w => optionValues.Any(v => v.WorkItemId == w.Id));
                }

                return items;

            default:
            {
                var matching = MatchingValues(predicate);
                return items.Where(w => matching.Any(v => v.WorkItemId == w.Id));
            }
        }
    }

    // The field's live values that satisfy a value-level predicate.
    private IQueryable<WorkItemFieldEntity> MatchingValues(FieldPredicate predicate)
    {
        switch (predicate)
        {
            case IsNotEmptyPredicate p:
                return LiveValues(p.FieldId);

            case TextEqualsPredicate p:
            {
                var text = p.Value;
                return LiveValues(p.FieldId).Where(v => v.ValueText == text);
            }

            case TextContainsPredicate p:
            {
                var text = p.Value;
                return LiveValues(p.FieldId).Where(v => v.ValueText != null && v.ValueText.Contains(text));
            }

            case NumberRangePredicate p:
            {
                var values = LiveValues(p.FieldId).Where(v => v.ValueNumber != null);
                if (p.Min is { } min)
                {
                    var bound = min.Value;
                    values = min.Inclusive ? values.Where(v => v.ValueNumber >= bound) : values.Where(v => v.ValueNumber > bound);
                }

                if (p.Max is { } max)
                {
                    var bound = max.Value;
                    values = max.Inclusive ? values.Where(v => v.ValueNumber <= bound) : values.Where(v => v.ValueNumber < bound);
                }

                return values;
            }

            case DateRangePredicate p:
            {
                var values = LiveValues(p.FieldId).Where(v => v.ValueDate != null);
                if (p.Min is { } min)
                {
                    var bound = min.Value;
                    values = min.Inclusive ? values.Where(v => v.ValueDate >= bound) : values.Where(v => v.ValueDate > bound);
                }

                if (p.Max is { } max)
                {
                    var bound = max.Value;
                    values = max.Inclusive ? values.Where(v => v.ValueDate <= bound) : values.Where(v => v.ValueDate < bound);
                }

                return values;
            }

            case BoolEqualsPredicate p:
            {
                var flag = p.Value;
                return LiveValues(p.FieldId).Where(v => v.ValueBool == flag);
            }

            case OptionAnyOfPredicate p:
            {
                var ids = p.OptionIds.Select(id => (Guid?)id).ToList();
                return LiveValues(p.FieldId).Where(v => ids.Contains(v.ValueOptionId));
            }

            case UserAnyOfPredicate p:
            {
                var ids = p.UserIds.Select(id => (Guid?)id).ToList();
                return LiveValues(p.FieldId).Where(v => ids.Contains(v.ValueUserId));
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(predicate), predicate.GetType().Name, "Unknown field predicate.");
        }
    }

    private IOrderedQueryable<WorkItemEntity> ApplySort(IQueryable<WorkItemEntity> items, ResolvedWorkItemSort? sort)
    {
        var projects = dbContext.Projects.Where(p => p.DeletedAt == null);

        var ordered = sort is null
            ? OrderByStatus(items, descending: false)
            : OrderBy(items, sort);

        // Stable tie-break regardless of the sort: project key, then item number.
        return ordered
            .ThenBy(w => projects.Where(p => p.Id == w.ProjectId).Select(p => p.Key).FirstOrDefault())
            .ThenBy(w => w.Number);
    }

    private IOrderedQueryable<WorkItemEntity> OrderBy(IQueryable<WorkItemEntity> items, ResolvedWorkItemSort sort)
    {
        var descending = sort.Descending;

        return sort.By switch
        {
            WorkItemSortBy.Number => descending ? items.OrderByDescending(w => w.Number) : items.OrderBy(w => w.Number),
            WorkItemSortBy.Title => descending ? items.OrderByDescending(w => w.Title) : items.OrderBy(w => w.Title),
            WorkItemSortBy.CreatedAt => descending ? items.OrderByDescending(w => w.CreatedAt) : items.OrderBy(w => w.CreatedAt),
            WorkItemSortBy.Points => OrderByNullsLast(items, w => w.Points, descending),
            WorkItemSortBy.UpdatedAt => OrderByNullsLast(items, w => w.UpdatedAt, descending),
            WorkItemSortBy.Status => OrderByStatus(items, descending),
            WorkItemSortBy.Field => OrderByField(items, sort.FieldId!.Value, sort.FieldDataType!.Value, descending),
            _ => throw new ArgumentOutOfRangeException(nameof(sort), sort.By, "Unknown sort key."),
        };
    }

    // Same order as GET /work-items: status category, then status name. The category is stored as a
    // string, so it's mapped back to its enum order rather than sorted alphabetically.
    private IOrderedQueryable<WorkItemEntity> OrderByStatus(IQueryable<WorkItemEntity> items, bool descending)
    {
        var statuses = LiveStatuses();
        Expression<Func<WorkItemEntity, int>> category = w => statuses
            .Where(s => s.Id == w.StatusId)
            .Select(s => s.Category == StatusCategory.ToDo ? 0 : s.Category == StatusCategory.InProgress ? 1 : 2)
            .FirstOrDefault();
        Expression<Func<WorkItemEntity, string?>> name = w => statuses.Where(s => s.Id == w.StatusId).Select(s => s.Name).FirstOrDefault();

        return descending
            ? items.OrderByDescending(category).ThenByDescending(name)
            : items.OrderBy(category).ThenBy(name);
    }

    private IOrderedQueryable<WorkItemEntity> OrderByField(IQueryable<WorkItemEntity> items, Guid fieldId, WorkItemFieldDataType dataType, bool descending)
    {
        var values = LiveValues(fieldId);

        switch (dataType)
        {
            case WorkItemFieldDataType.Text:
                return OrderByNullsLast(items, w => values.Where(v => v.WorkItemId == w.Id).Select(v => v.ValueText).FirstOrDefault(), descending);

            case WorkItemFieldDataType.Number:
                return OrderByNullsLast(items, w => values.Where(v => v.WorkItemId == w.Id).Select(v => v.ValueNumber).FirstOrDefault(), descending);

            case WorkItemFieldDataType.Date:
            case WorkItemFieldDataType.DateTime:
                return OrderByNullsLast(items, w => values.Where(v => v.WorkItemId == w.Id).Select(v => v.ValueDate).FirstOrDefault(), descending);

            case WorkItemFieldDataType.Bool:
                return OrderByNullsLast(items, w => values.Where(v => v.WorkItemId == w.Id).Select(v => v.ValueBool).FirstOrDefault(), descending);

            case WorkItemFieldDataType.Option:
            {
                var options = dbContext.TplWorkItemFieldOptions.Where(o => o.DeletedAt == null);
                return OrderByNullsLast(
                    items,
                    w => options.Where(o => values.Any(v => v.WorkItemId == w.Id && v.ValueOptionId == o.Id)).Select(o => (int?)o.Rank).FirstOrDefault(),
                    descending);
            }

            case WorkItemFieldDataType.User:
            {
                var users = dbContext.Users.Where(u => u.DeletedAt == null);
                return OrderByNullsLast(
                    items,
                    w => users.Where(u => values.Any(v => v.WorkItemId == w.Id && v.ValueUserId == u.Id)).Select(u => u.FirstName + " " + u.LastName).FirstOrDefault(),
                    descending);
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(dataType), dataType, "This field type can't be sorted by.");
        }
    }

    // Items whose key is null sort last in both directions: first by "is the key null", then by the key.
    private static IOrderedQueryable<WorkItemEntity> OrderByNullsLast<TKey>(IQueryable<WorkItemEntity> items, Expression<Func<WorkItemEntity, TKey>> key, bool descending)
    {
        var isNull = Expression.Lambda<Func<WorkItemEntity, int>>(
            Expression.Condition(
                Expression.Equal(key.Body, Expression.Constant(null, typeof(TKey))),
                Expression.Constant(1),
                Expression.Constant(0)),
            key.Parameters);

        var nullsLast = items.OrderBy(isNull);
        return descending ? nullsLast.ThenByDescending(key) : nullsLast.ThenBy(key);
    }

    private IQueryable<WorkItemFieldEntity> LiveValues(Guid fieldId)
        => dbContext.WorkItemFields.Where(v => v.DeletedAt == null && v.FieldId == fieldId);

    private IQueryable<TplWorkItemStatusEntity> LiveStatuses()
        => dbContext.TplWorkItemStatuses.Where(s => s.DeletedAt == null);
}
