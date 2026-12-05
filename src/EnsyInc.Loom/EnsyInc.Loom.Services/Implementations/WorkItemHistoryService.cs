using System.Data.SqlTypes;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class WorkItemHistoryService(
    IWorkItemRevisionRepo revisionRepo,
    IWorkItemRevisionChangeRepo changeRepo,
    IWorkItemRepo workItemRepo,
    ProjectAccess projectAccess) : IWorkItemHistoryService
{
    public async Task<Result<IEnumerable<WorkItemRevisionWithChanges>>> GetHistory(Caller caller, Guid workItemId, CancellationToken ct)
    {
        // Read including deleted items, whose history stays readable to those who can see their project.
        var projectId = await workItemRepo.GetProjectIdIncludingDeleted(workItemId, ct);
        if (projectId.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(projectId.Error);
        }

        if (projectId.Data is null)
        {
            return Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(new WorkItemNotFoundError());
        }

        var access = await projectAccess.RequireView(caller, projectId.Data.Value, ct, new WorkItemNotFoundError());
        if (access.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(access.Error);
        }

        var revisions = await revisionRepo.GetManyByExpression(r => r.WorkItemId == workItemId, ct);
        if (revisions.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(new UnexpectedError());
        }

        // No history: only a live item has an (empty) history. A deleted item always has at
        // least its Deleted revision, unless it was deleted before history was recorded.
        if (!revisions.Data.Any())
        {
            var itemCheck = await CheckWorkItemExists(workItemId, ct);
            return itemCheck.HasError
                ? Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(itemCheck.Error)
                : Result.Ok(Enumerable.Empty<WorkItemRevisionWithChanges>());
        }

        var revisionIds = revisions.Data.Select(r => r.Id).ToHashSet();
        var changes = await changeRepo.GetManyByExpression(c => revisionIds.Contains(c.RevisionId), ct);
        if (changes.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(new UnexpectedError());
        }

        var hidden = await GetReferencedItemsNotVisible(caller, changes.Data, ct);
        if (hidden.HasError)
        {
            return Result.FromError<IEnumerable<WorkItemRevisionWithChanges>>(hidden.Error);
        }

        // Ids are sequential in SQL Server's uniqueidentifier ordering (not Guid.CompareTo's), so
        // SqlGuid breaks CreatedAt ties in the order the rows were inserted.
        var changesByRevision = changes.Data
            .Where(c => !IsHiddenLink(c, hidden.Data))
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => new SqlGuid(c.Id))
            .GroupBy(c => c.RevisionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<WorkItemRevisionChange>)[.. g.Select(c => Redact(c.ToCoreModel(), hidden.Data))]);

        // A revision whose only changes were hidden links (a link added or removed) would say nothing but
        // that something happened, so it is left out too.
        var revisionIdsWithChanges = changes.Data.Select(c => c.RevisionId).ToHashSet();

        var history = revisions.Data
            .Where(r => changesByRevision.ContainsKey(r.Id) || !revisionIdsWithChanges.Contains(r.Id))
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => new SqlGuid(r.Id))
            .Select(r => new WorkItemRevisionWithChanges(
                r.ToCoreModel(),
                changesByRevision.TryGetValue(r.Id, out var revisionChanges) ? revisionChanges : []));

        return Result.Ok(history);
    }

    /// <summary>
    /// A parent change is about the visible item itself, so it stays, but a side pointing at a parent the caller can't
    /// see loses its ref id and value: they see that the parent changed, not to or from what.
    /// </summary>
    private static WorkItemRevisionChange Redact(WorkItemRevisionChange change, IReadOnlySet<Guid> hiddenItemIds)
    {
        if (change.Property != WorkItemRevisionProperty.Parent)
        {
            return change;
        }

        var hideOld = change.OldRefId is { } oldId && hiddenItemIds.Contains(oldId);
        var hideNew = change.NewRefId is { } newId && hiddenItemIds.Contains(newId);

        return change with
        {
            OldRefId = hideOld ? null : change.OldRefId,
            OldValue = hideOld ? null : change.OldValue,
            NewRefId = hideNew ? null : change.NewRefId,
            NewValue = hideNew ? null : change.NewValue,
        };
    }

    private static bool IsHiddenLink(WorkItemRevisionChangeEntity change, IReadOnlySet<Guid> hiddenItemIds)
        => change.Property == WorkItemRevisionProperty.Link
            && ((change.OldRefId is { } oldId && hiddenItemIds.Contains(oldId))
                || (change.NewRefId is { } newId && hiddenItemIds.Contains(newId)));

    /// <summary>
    /// The work items referenced by link and parent changes that are (or, if deleted, were) in a project the caller
    /// can't see, so the history doesn't reveal them. None for a site admin.
    /// </summary>
    private async Task<Result<IReadOnlySet<Guid>>> GetReferencedItemsNotVisible(Caller caller, IEnumerable<WorkItemRevisionChangeEntity> changes, CancellationToken ct)
    {
        var visibility = await projectAccess.GetVisibleProjects(caller, ct);
        if (visibility.HasError)
        {
            return Result.FromError<IReadOnlySet<Guid>>(visibility.Error);
        }

        var linkedIds = changes
            .Where(c => c.Property is WorkItemRevisionProperty.Link or WorkItemRevisionProperty.Parent)
            .SelectMany(c => new[] { c.OldRefId, c.NewRefId })
            .OfType<Guid>()
            .ToHashSet();

        if (visibility.Data.IsUnrestricted || linkedIds.Count == 0)
        {
            return Result.Ok<IReadOnlySet<Guid>>(new HashSet<Guid>());
        }

        var projectIds = await workItemRepo.GetProjectIdsIncludingDeleted(linkedIds, ct);
        if (projectIds.HasError)
        {
            return Result.FromError<IReadOnlySet<Guid>>(projectIds.Error);
        }

        return Result.Ok<IReadOnlySet<Guid>>(
            projectIds.Data.Where(p => !visibility.Data.CanSee(p.Value)).Select(p => p.Key).ToHashSet());
    }

    private async Task<Result> CheckWorkItemExists(Guid id, CancellationToken ct)
    {
        var result = await workItemRepo.GetById(id, ct);
        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<WorkItemEntity> => Result.FromError(new WorkItemNotFoundError()),
                _ => Result.FromError(new UnexpectedError()),
            };
        }

        return Result.Ok();
    }
}
