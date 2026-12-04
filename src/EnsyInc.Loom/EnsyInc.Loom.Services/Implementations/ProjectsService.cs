using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class ProjectsService(IProjectRepo projectRepo, IProjectWorkItemTypeRepo projectTypeRepo, ISprintRepo sprintRepo, ISavedQueryRepo savedQueryRepo, IUnitOfWork unitOfWork) : IProjectsService
{
    public async Task<Result<IEnumerable<Project>>> ListProjects(CancellationToken ct)
    {
        var result = await projectRepo.GetAll(ct);
        return result.HasError
            ? Result.FromError<IEnumerable<Project>>(new UnexpectedError())
            : Result.Ok(result.Data.Select(e => e.ToCoreModel()));
    }

    public async Task<Result<Project>> GetProject(Guid id, CancellationToken ct)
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

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<Project>> CreateProject(Project project, CancellationToken ct)
    {
        var result = await projectRepo.Insert(project.ToEntityModel(), ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                UniqueConstraintViolationError => await BuildKeyAlreadyExistsError(project.Key, ct),
                _ => Result.FromError<Project>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<Project>> UpdateProject(Guid id, string name, CancellationToken ct)
    {
        var existing = await GetProject(id, ct);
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

    public Task<Result> SoftDeleteProject(Guid id, CancellationToken ct)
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

            return savedQueriesResult.HasError && savedQueriesResult.Error is not BulkDeleteOperationFailedError
                ? Result.FromError(new UnexpectedError())
                : Result.Ok();
        }, ct);

    private async Task<Result<Project>> BuildKeyAlreadyExistsError(string key, CancellationToken ct)
    {
        var existing = await projectRepo.GetByExpression(p => p.Key == key, ct);

        return existing.HasError
            ? Result.FromError<Project>(new UnexpectedError())
            : Result.FromError<Project>(new ProjectKeyAlreadyExistsError(existing.Data.Id));
    }
}
