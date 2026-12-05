using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class SavedQueriesService(
    ISavedQueryRepo savedQueryRepo,
    IProjectRepo projectRepo,
    IWorkItemQueriesService queriesService,
    ProjectAccess projectAccess) : ISavedQueriesService
{
    public async Task<Result<IEnumerable<SavedQuery>>> ListSavedQueries(Guid callerId, Guid? projectId, CancellationToken ct)
    {
        var result = projectId is { } pid
            ? await savedQueryRepo.GetManyByExpression(q => (q.OwnerId == callerId || q.IsShared) && q.ProjectId == pid, ct)
            : await savedQueryRepo.GetManyByExpression(q => q.OwnerId == callerId || q.IsShared, ct);

        if (result.HasError)
        {
            return Result.FromError<IEnumerable<SavedQuery>>(new UnexpectedError());
        }

        var queries = result.Data
            .Select(e => e.ToCoreModel())
            .OrderBy(q => q.Name, StringComparer.Ordinal)
            .ThenBy(q => q.Id)
            .ToList();

        return Result.Ok<IEnumerable<SavedQuery>>(queries);
    }

    public async Task<Result<SavedQuery>> GetSavedQuery(Guid id, Guid callerId, CancellationToken ct)
    {
        var result = await savedQueryRepo.GetById(id, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<SavedQueryEntity> => Result.FromError<SavedQuery>(new SavedQueryNotFoundError()),
                _ => Result.FromError<SavedQuery>(new UnexpectedError()),
            };
        }

        var query = result.Data.ToCoreModel();

        return IsVisibleTo(query, callerId)
            ? Result.Ok(query)
            : Result.FromError<SavedQuery>(new SavedQueryNotFoundError());
    }

    public async Task<Result<SavedQuery>> CreateSavedQuery(Caller caller, SavedQuery query, CancellationToken ct)
    {
        var valid = await EnsureValid(caller, query.ProjectId, query.Filter, query.Sort, ct);
        if (valid.HasError)
        {
            return Result.FromError<SavedQuery>(valid.Error);
        }

        var result = await savedQueryRepo.Insert(query.ToEntityModel(), ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                UniqueConstraintViolationError => await BuildNameAlreadyExistsError(query.OwnerId, query.Name, ct),
                _ => Result.FromError<SavedQuery>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<SavedQuery>> UpdateSavedQuery(
        Guid id,
        Caller caller,
        string name,
        Guid? projectId,
        bool isShared,
        WorkItemFilter filter,
        WorkItemSort? sort,
        CancellationToken ct)
    {
        var existing = await GetSavedQuery(id, caller.UserId, ct);
        if (existing.HasError)
        {
            return Result.FromError<SavedQuery>(existing.Error);
        }

        if (existing.Data.OwnerId != caller.UserId)
        {
            return Result.FromError<SavedQuery>(new SavedQueryNotOwnerError());
        }

        var valid = await EnsureValid(caller, projectId, filter, sort, ct);
        if (valid.HasError)
        {
            return Result.FromError<SavedQuery>(valid.Error);
        }

        var definition = SavedQueryMapper.SerializeDefinition(filter, sort);
        var updateResult = await savedQueryRepo.Update(id, updates =>
        {
            updates.AddUpdate(q => q.Name, _ => name);
            updates.AddUpdate(q => q.ProjectId, _ => projectId);
            updates.AddUpdate(q => q.IsShared, _ => isShared);
            updates.AddUpdate(q => q.Definition, _ => definition);
        }, ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<SavedQuery>(new SavedQueryNotFoundError()),
                UniqueConstraintViolationError => await BuildNameAlreadyExistsError(caller.UserId, name, ct),
                _ => Result.FromError<SavedQuery>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing.Data with
        {
            Name = name,
            ProjectId = projectId,
            IsShared = isShared,
            Filter = filter,
            Sort = sort,
            UpdatedAt = DateTime.UtcNow,
        });
    }

    public async Task<Result> SoftDeleteSavedQuery(Guid id, Guid callerId, CancellationToken ct)
    {
        var existing = await GetSavedQuery(id, callerId, ct);
        if (existing.HasError)
        {
            return existing.Error is SavedQueryNotFoundError
                ? Result.Ok()
                : Result.FromError(existing.Error);
        }

        if (existing.Data.OwnerId != callerId)
        {
            return Result.FromError(new SavedQueryNotOwnerError());
        }

        var result = await savedQueryRepo.SoftDelete(id, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                DeleteOperationFailedError => Result.Ok(),
                _ => Result.FromError(new UnexpectedError()),
            };
        }

        return Result.Ok();
    }

    public async Task<Result<WorkItemQueryPage>> RunSavedQuery(Guid id, Caller caller, QueryPaging paging, CancellationToken ct)
    {
        var existing = await GetSavedQuery(id, caller.UserId, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItemQueryPage>(existing.Error);
        }

        var query = existing.Data;

        return await queriesService.RunQuery(
            query.Filter,
            query.Sort,
            query.ProjectId,
            caller,
            paging,
            InvalidConditionHandling.MatchNothing,
            ct);
    }

    private static bool IsVisibleTo(SavedQuery query, Guid callerId)
        => query.OwnerId == callerId || query.IsShared;

    /// <summary>
    /// Checks the query's project, if it has one, exists and the caller can see it (else <see cref="ProjectNotFoundError"/>),
    /// then validates its filter and sort.
    /// </summary>
    private async Task<Result> EnsureValid(Caller caller, Guid? projectId, WorkItemFilter filter, WorkItemSort? sort, CancellationToken ct)
    {
        if (projectId is { } pid)
        {
            var project = await projectRepo.GetById(pid, ct);
            if (project.HasError)
            {
                return project.Error is EntityNotFoundError<ProjectEntity>
                    ? Result.FromError(new ProjectNotFoundError())
                    : Result.FromError(new UnexpectedError());
            }

            var access = await projectAccess.RequireView(caller, pid, ct);
            if (access.HasError)
            {
                return access;
            }
        }

        return await queriesService.ValidateQuery(filter, sort, ct);
    }

    private async Task<Result<SavedQuery>> BuildNameAlreadyExistsError(Guid ownerId, string name, CancellationToken ct)
    {
        var existing = await savedQueryRepo.GetByExpression(q => q.OwnerId == ownerId && q.Name == name, ct);

        return existing.HasError
            ? Result.FromError<SavedQuery>(new UnexpectedError())
            : Result.FromError<SavedQuery>(new SavedQueryNameAlreadyExistsError(existing.Data.Id));
    }
}
