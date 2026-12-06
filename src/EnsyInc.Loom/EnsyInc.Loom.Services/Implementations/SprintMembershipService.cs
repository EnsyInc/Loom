using System.Data.SqlTypes;
using System.Globalization;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class SprintMembershipService(
    ISprintRepo sprintRepo,
    ISprintWorkItemRepo sprintWorkItemRepo,
    IWorkItemRepo workItemRepo,
    IProjectRepo projectRepo,
    IWorkItemRevisionRepo revisionRepo,
    IWorkItemRevisionChangeRepo changeRepo,
    ITplWorkItemStatusRepo statusRepo,
    ProjectAccess projectAccess) : ISprintMembershipService
{
    public async Task<Result<IEnumerable<SprintItem>>> ListSprintItems(Caller caller, Guid sprintId, CancellationToken ct)
    {
        var sprint = await GetSprint(caller, sprintId, ct);
        if (sprint.HasError)
        {
            return Result.FromError<IEnumerable<SprintItem>>(sprint.Error);
        }

        var stints = await GetSprintStintsWithLiveItems(sprintId, ct);
        if (stints.HasError)
        {
            return Result.FromError<IEnumerable<SprintItem>>(stints.Error);
        }

        var (stintList, itemsById) = stints.Data;
        if (stintList.Count == 0)
        {
            return Result.Ok(Enumerable.Empty<SprintItem>());
        }

        // An item can only be moved into a sprint of its own project, so every item shares the sprint's key.
        var project = await projectRepo.GetById(sprint.Data.ProjectId, ct);
        if (project.HasError)
        {
            return Result.FromError<IEnumerable<SprintItem>>(new UnexpectedError());
        }

        var sprintItems = stintList
            .Select(s => new SprintItem(
                s,
                itemsById[s.WorkItemId],
                RevisionSnapshots.ItemKey(project.Data.Key, itemsById[s.WorkItemId].Number)))
            .ToList();

        return Result.Ok<IEnumerable<SprintItem>>(sprintItems);
    }

    public async Task<Result<IEnumerable<WorkItemSprintStint>>> ListWorkItemSprints(Caller caller, Guid workItemId, CancellationToken ct)
    {
        var item = await workItemRepo.GetById(workItemId, ct);
        if (item.HasError)
        {
            return item.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError<IEnumerable<WorkItemSprintStint>>(new WorkItemNotFoundError()),
                _ => Result.FromError<IEnumerable<WorkItemSprintStint>>(new UnexpectedError()),
            };
        }

        // An item can only be moved into a sprint of its own project, so seeing the item's project means seeing
        // every sprint it has been in.
        var access = await projectAccess.RequireView(caller, item.Data.ProjectId, ct, new WorkItemNotFoundError());
        if (access.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemSprintStint>>(access.Error);
        }

        var stints = await sprintWorkItemRepo.GetManyByExpression(m => m.WorkItemId == workItemId, ct);
        if (stints.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemSprintStint>>(new UnexpectedError());
        }

        var sprintIds = stints.Data.Select(s => s.SprintId).ToHashSet();
        if (sprintIds.Count == 0)
        {
            return Result.Ok(Enumerable.Empty<WorkItemSprintStint>());
        }

        var sprints = await sprintRepo.GetManyByExpression(s => sprintIds.Contains(s.Id), ct);
        if (sprints.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemSprintStint>>(new UnexpectedError());
        }

        var nameBySprintId = sprints.Data.ToDictionary(s => s.Id, s => s.Name);
        var result = OrderByJoined(stints.Data)
            .Where(s => nameBySprintId.ContainsKey(s.SprintId))
            .Select(s => new WorkItemSprintStint(s, nameBySprintId[s.SprintId]))
            .ToList();

        return Result.Ok<IEnumerable<WorkItemSprintStint>>(result);
    }

    public async Task<Result<SprintBurndown>> GetBurndown(Caller caller, Guid sprintId, CancellationToken ct)
    {
        var sprintResult = await GetSprint(caller, sprintId, ct);
        if (sprintResult.HasError)
        {
            return Result.FromError<SprintBurndown>(sprintResult.Error);
        }

        var sprint = sprintResult.Data;
        if (sprint.State == SprintState.Planned)
        {
            return Result.Ok(new SprintBurndown(sprint.Id, sprint.Capacity, []));
        }

        var stints = await GetSprintStintsWithLiveItems(sprintId, ct);
        if (stints.HasError)
        {
            return Result.FromError<SprintBurndown>(stints.Error);
        }

        var (stintList, itemsById) = stints.Data;
        var changes = await LoadStatusAndPointsChanges(itemsById.Keys, ct);
        if (changes.HasError)
        {
            return Result.FromError<SprintBurndown>(changes.Error);
        }

        var burndownItems = itemsById.Values.ToDictionary(
            i => i.Id,
            i =>
            {
                var itemChanges = changes.Data.GetValueOrDefault(i.Id) ?? [];
                return new BurndownItem(
                    i.StatusId,
                    i.Points,
                    [.. itemChanges
                        .Where(c => c.Change.Property == WorkItemRevisionProperty.Status)
                        .Select(c => new BurndownValueChange<Guid?>(c.At, c.Change.OldRefId, c.Change.NewRefId))],
                    [.. itemChanges
                        .Where(c => c.Change.Property == WorkItemRevisionProperty.Points)
                        .Select(c => new BurndownValueChange<decimal?>(c.At, ParsePoints(c.Change.OldValue), ParsePoints(c.Change.NewValue)))]);
            });

        var statusIds = burndownItems.Values
            .SelectMany(i => i.StatusChanges.SelectMany(c => new[] { c.OldValue, c.NewValue }).Append(i.StatusId))
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .ToHashSet();

        var categoryByStatusId = new Dictionary<Guid, StatusCategory>();
        if (statusIds.Count > 0)
        {
            var statuses = await statusRepo.GetManyByExpression(s => statusIds.Contains(s.Id), ct);
            if (statuses.HasError)
            {
                return Result.FromError<SprintBurndown>(new UnexpectedError());
            }

            foreach (var status in statuses.Data)
            {
                categoryByStatusId[status.Id] = status.Category;
            }
        }

        var days = SprintBurndownCalculator.Calculate(
            sprint,
            stintList,
            burndownItems,
            categoryByStatusId,
            DateOnly.FromDateTime(DateTime.UtcNow));

        return Result.Ok(new SprintBurndown(sprint.Id, sprint.Capacity, days));
    }

    /// <summary>
    /// Loads the sprint, if the caller can see its project. A missing sprint and one in a project the caller can't
    /// see both fail with <see cref="SprintNotFoundError"/>.
    /// </summary>
    private async Task<Result<Sprint>> GetSprint(Caller caller, Guid id, CancellationToken ct)
    {
        var result = await sprintRepo.GetById(id, ct);
        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<SprintEntity> => Result.FromError<Sprint>(new SprintNotFoundError()),
                _ => Result.FromError<Sprint>(new UnexpectedError()),
            };
        }

        var access = await projectAccess.RequireView(caller, result.Data.ProjectId, ct, new SprintNotFoundError());

        return access.HasError
            ? Result.FromError<Sprint>(access.Error)
            : Result.Ok(result.Data.ToCoreModel());
    }

    /// <summary>
    /// The sprint's stints whose item is still live, ordered by when they joined, and those items by id.
    /// </summary>
    private async Task<Result<(IReadOnlyList<SprintWorkItem> Stints, IReadOnlyDictionary<Guid, WorkItem> ItemsById)>> GetSprintStintsWithLiveItems(
        Guid sprintId,
        CancellationToken ct)
    {
        var stints = await sprintWorkItemRepo.GetManyByExpression(m => m.SprintId == sprintId, ct);
        if (stints.HasError)
        {
            return Result.FromError<(IReadOnlyList<SprintWorkItem>, IReadOnlyDictionary<Guid, WorkItem>)>(new UnexpectedError());
        }

        var itemIds = stints.Data.Select(s => s.WorkItemId).ToHashSet();
        if (itemIds.Count == 0)
        {
            return Result.Ok<(IReadOnlyList<SprintWorkItem>, IReadOnlyDictionary<Guid, WorkItem>)>(([], new Dictionary<Guid, WorkItem>()));
        }

        // Soft-deleted items are filtered out here, which drops their stints below.
        var items = await workItemRepo.GetManyByExpression(w => itemIds.Contains(w.Id), ct);
        if (items.HasError)
        {
            return Result.FromError<(IReadOnlyList<SprintWorkItem>, IReadOnlyDictionary<Guid, WorkItem>)>(new UnexpectedError());
        }

        var itemsById = items.Data.ToDictionary(w => w.Id, w => w.ToCoreModel());
        IReadOnlyList<SprintWorkItem> liveStints = [.. OrderByJoined(stints.Data).Where(s => itemsById.ContainsKey(s.WorkItemId))];

        return Result.Ok<(IReadOnlyList<SprintWorkItem>, IReadOnlyDictionary<Guid, WorkItem>)>((liveStints, itemsById));
    }

    /// <summary>
    /// The Status and Points changes recorded on each of <paramref name="itemIds"/>, with the time of
    /// the revision that made them, oldest first.
    /// </summary>
    private async Task<Result<IReadOnlyDictionary<Guid, IReadOnlyList<(DateTime At, WorkItemRevisionChange Change)>>>> LoadStatusAndPointsChanges(
        IEnumerable<Guid> itemIds,
        CancellationToken ct)
    {
        var ids = itemIds.ToHashSet();
        if (ids.Count == 0)
        {
            return Result.Ok<IReadOnlyDictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>>(
                new Dictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>());
        }

        var revisions = await revisionRepo.GetManyByExpression(r => ids.Contains(r.WorkItemId), ct);
        if (revisions.HasError)
        {
            return Result.FromError<IReadOnlyDictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>>(new UnexpectedError());
        }

        var revisionsById = revisions.Data.ToDictionary(r => r.Id);
        var revisionIds = revisionsById.Keys.ToHashSet();
        if (revisionIds.Count == 0)
        {
            return Result.Ok<IReadOnlyDictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>>(
                new Dictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>());
        }

        var changes = await changeRepo.GetManyByExpression(
            c => revisionIds.Contains(c.RevisionId)
                && (c.Property == WorkItemRevisionProperty.Status || c.Property == WorkItemRevisionProperty.Points),
            ct);
        if (changes.HasError)
        {
            return Result.FromError<IReadOnlyDictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>>(new UnexpectedError());
        }

        // Ids are sequential in SQL Server's uniqueidentifier ordering (not Guid.CompareTo's), so
        // SqlGuid breaks CreatedAt ties in the order the rows were inserted.
        var byItem = changes.Data
            .Select(c => (Revision: revisionsById[c.RevisionId], Change: c))
            .OrderBy(x => x.Revision.CreatedAt)
            .ThenBy(x => new SqlGuid(x.Revision.Id))
            .ThenBy(x => new SqlGuid(x.Change.Id))
            .GroupBy(x => x.Revision.WorkItemId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<(DateTime, WorkItemRevisionChange)>)[.. g.Select(x => (x.Revision.CreatedAt, x.Change.ToCoreModel()))]);

        return Result.Ok<IReadOnlyDictionary<Guid, IReadOnlyList<(DateTime, WorkItemRevisionChange)>>>(byItem);
    }

    private static IEnumerable<SprintWorkItem> OrderByJoined(IEnumerable<SprintWorkItemEntity> stints)
        => stints
            .OrderBy(s => s.JoinedAt)
            .ThenBy(s => new SqlGuid(s.Id))
            .Select(s => s.ToCoreModel());

    /// <summary>Reads back a points snapshot written by <see cref="RevisionSnapshots.Points"/>.</summary>
    private static decimal? ParsePoints(string? value)
        => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var points) ? points : null;
}
