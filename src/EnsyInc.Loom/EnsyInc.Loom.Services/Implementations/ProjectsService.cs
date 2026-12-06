using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class ProjectsService(IProjectRepo projectRepo, IProjectWorkItemTypeRepo projectTypeRepo, ISprintRepo sprintRepo, ISavedQueryRepo savedQueryRepo, IProjectMemberRepo memberRepo, IUnitOfWork unitOfWork, ProjectAccess projectAccess) : IProjectsService
{
    public async Task<Result<IEnumerable<Project>>> ListProjects(Caller caller, CancellationToken ct)
    {
        var visibility = await projectAccess.GetVisibleProjects(caller, ct);
        if (visibility.HasError)
        {
            return Result.FromError<IEnumerable<Project>>(visibility.Error);
        }

        var visibleIds = visibility.Data.ProjectIds;
        var result = visibility.Data.IsUnrestricted
            ? await projectRepo.GetAll(ct)
            : await projectRepo.GetManyByExpression(p => visibleIds.Contains(p.Id), ct);

        return result.HasError
            ? Result.FromError<IEnumerable<Project>>(new UnexpectedError())
            : Result.Ok(result.Data.Select(e => e.ToCoreModel()));
    }

    public Task<Result<Project>> GetProject(Caller caller, Guid id, CancellationToken ct)
        => GetProjectRequiring(caller, id, ProjectRole.Viewer, ct);

    public async Task<Result<IReadOnlyDictionary<Guid, string>>> GetProjectKeys(IEnumerable<Guid> projectIds, CancellationToken ct)
    {
        var ids = projectIds.ToHashSet();
        if (ids.Count == 0)
        {
            return Result.Ok<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        }

        var projects = await projectRepo.GetManyByExpression(p => ids.Contains(p.Id), ct);

        return projects.HasError
            ? Result.FromError<IReadOnlyDictionary<Guid, string>>(new UnexpectedError())
            : Result.Ok<IReadOnlyDictionary<Guid, string>>(projects.Data.ToDictionary(p => p.Id, p => p.Key));
    }

    public async Task<Result<Project>> CreateProject(Caller caller, Project project, CancellationToken ct)
    {
        ProjectEntity? created = null;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var result = await projectRepo.Insert(project.ToEntityModel(), ct);

            if (result.HasError)
            {
                return result.Error switch
                {
                    // Passed out as-is so the duplicate key is looked up after the rollback.
                    UniqueConstraintViolationError => Result.FromError(result.Error),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            // The creator becomes the project's first Admin.
            var creator = new ProjectMember { ProjectId = result.Data.Id, UserId = caller.UserId, Role = ProjectRole.Admin };
            var memberResult = await memberRepo.Insert(creator.ToEntityModel(), ct);
            if (memberResult.HasError)
            {
                return Result.FromError(new UnexpectedError());
            }

            created = result.Data;
            return Result.Ok();
        }, ct);

        if (transactionResult.HasError)
        {
            return transactionResult.Error switch
            {
                UniqueConstraintViolationError => await BuildKeyAlreadyExistsError(caller, project.Key, ct),
                _ => Result.FromError<Project>(new UnexpectedError()),
            };
        }

        return Result.Ok(created!.ToCoreModel());
    }

    public async Task<Result<Project>> UpdateProject(Caller caller, Guid id, string name, CancellationToken ct)
    {
        var existing = await GetProjectRequiring(caller, id, ProjectRole.Admin, ct);
        if (existing.HasError)
        {
            return Result.FromError<Project>(existing.Error);
        }

        var updateResult = await projectRepo.Update(id, updates => updates.AddUpdate(p => p.Name, _ => name), ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<Project>(new ProjectNotFoundError()),
                _ => Result.FromError<Project>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing.Data with { Name = name, UpdatedAt = DateTime.UtcNow });
    }

    public async Task<Result> SoftDeleteProject(Caller caller, Guid id, CancellationToken ct)
    {
        // Already gone means there's nothing to delete (deletes are idempotent).
        var existing = await projectRepo.GetById(id, ct);
        if (existing.HasError)
        {
            return existing.Error is EntityNotFoundError<ProjectEntity> ? Result.Ok() : Result.FromError(new UnexpectedError());
        }

        // A project the caller can't see is, to them, already gone too.
        var access = await projectAccess.RequireForDelete(caller, id, ProjectRole.Admin, ct);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        return access.Data
            ? await DeleteProjectAndDependents(id, ct)
            : Result.Ok();
    }

    private Task<Result> DeleteProjectAndDependents(Guid id, CancellationToken ct)
        => unitOfWork.RunInTransaction(async () =>
        {
            var result = await projectRepo.SoftDelete(id, ct);

            if (result.HasError)
            {
                return result.Error switch
                {
                    DeleteOperationFailedError => Result.Ok(),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            // Also removes the project's opt-in links, so a work item type it used isn't left
            // permanently blocked from deletion by a link to a project that no longer exists.
            var linksResult = await projectTypeRepo.SoftDelete(l => l.ProjectId == id, ct);
            if (linksResult.HasError && linksResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            // The project's sprints go with it. Zero matches (no sprints) is fine.
            var sprintsResult = await sprintRepo.SoftDelete(s => s.ProjectId == id, ct);
            if (sprintsResult.HasError && sprintsResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            // So do the saved queries tied to it (anyone's). Zero matches is fine.
            var savedQueriesResult = await savedQueryRepo.SoftDelete(q => q.ProjectId == id, ct);
            if (savedQueriesResult.HasError && savedQueriesResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            // And its memberships. Zero matches (a project nobody was ever added to) is fine.
            var membersResult = await memberRepo.SoftDelete(m => m.ProjectId == id, ct);

            return membersResult.HasError && membersResult.Error is not BulkDeleteOperationFailedError
                ? Result.FromError(new UnexpectedError())
                : Result.Ok();
        }, ct);

    /// <summary>
    /// Loads the project, then checks the caller has at least <paramref name="required"/> in it. A missing
    /// project and one the caller can't see both fail with <see cref="ProjectNotFoundError"/>.
    /// </summary>
    private async Task<Result<Project>> GetProjectRequiring(Caller caller, Guid id, ProjectRole required, CancellationToken ct)
    {
        var result = await projectRepo.GetById(id, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<ProjectEntity> => Result.FromError<Project>(new ProjectNotFoundError()),
                _ => Result.FromError<Project>(new UnexpectedError()),
            };
        }

        var access = await projectAccess.Require(caller, id, required, ct);

        return access.HasError
            ? Result.FromError<Project>(access.Error)
            : Result.Ok(result.Data.ToCoreModel());
    }

    /// <summary>The clash, naming the existing project only if the caller can see it, so its existence isn't leaked.</summary>
    private async Task<Result<Project>> BuildKeyAlreadyExistsError(Caller caller, string key, CancellationToken ct)
    {
        var existing = await projectRepo.GetByExpression(p => p.Key == key, ct);
        if (existing.HasError)
        {
            return Result.FromError<Project>(new UnexpectedError());
        }

        // Keys are unique across all projects, so the clash itself can't be hidden; only which project it is.
        var role = await projectAccess.GetEffectiveRole(caller, existing.Data.Id, ct);
        if (role.HasError)
        {
            return Result.FromError<Project>(role.Error);
        }

        return Result.FromError<Project>(new ProjectKeyAlreadyExistsError(role.Data is null ? null : existing.Data.Id));
    }
}
