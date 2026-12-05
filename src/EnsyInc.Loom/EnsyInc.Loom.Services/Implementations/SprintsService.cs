using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class SprintsService(
    ISprintRepo sprintRepo,
    IProjectRepo projectRepo,
    IWorkItemRepo workItemRepo,
    ITplWorkItemStatusRepo statusRepo,
    IUnitOfWork unitOfWork,
    WorkItemHistoryWriter historyWriter,
    SprintMembershipWriter membershipWriter,
    ProjectAccess projectAccess) : ISprintsService
{
    public async Task<Result<IEnumerable<Sprint>>> ListSprints(Caller caller, Guid projectId, CancellationToken ct)
    {
        var projectExists = await EnsureProjectAccess(caller, projectId, ProjectRole.Viewer, ct);
        if (projectExists.HasError)
        {
            return Result.FromError<IEnumerable<Sprint>>(projectExists.Error);
        }

        var result = await sprintRepo.GetManyByExpression(s => s.ProjectId == projectId, ct);
        if (result.HasError)
        {
            return Result.FromError<IEnumerable<Sprint>>(new UnexpectedError());
        }

        var sprints = result.Data
            .Select(e => e.ToCoreModel())
            .OrderBy(s => s.StartDate)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToList();

        return Result.Ok<IEnumerable<Sprint>>(sprints);
    }

    public Task<Result<Sprint>> GetSprint(Caller caller, Guid id, CancellationToken ct)
        => GetSprintRequiring(caller, id, ProjectRole.Viewer, ct);

    public async Task<Result<Sprint>> CreateSprint(Caller caller, Sprint sprint, CancellationToken ct)
    {
        var projectExists = await EnsureProjectAccess(caller, sprint.ProjectId, ProjectRole.Contributor, ct);
        if (projectExists.HasError)
        {
            return Result.FromError<Sprint>(projectExists.Error);
        }

        var toInsert = sprint with { State = SprintState.Planned, StartedAt = null, ClosedAt = null };
        var result = await sprintRepo.Insert(toInsert.ToEntityModel(), ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                UniqueConstraintViolationError => await BuildNameAlreadyExistsError(sprint.ProjectId, sprint.Name, ct),
                _ => Result.FromError<Sprint>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<Sprint>> UpdateSprint(Caller caller, Guid id, string name, DateOnly startDate, DateOnly endDate, decimal? capacity, CancellationToken ct)
    {
        var existing = await GetSprintRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<Sprint>(existing.Error);
        }

        if (existing.Data.State == SprintState.Closed)
        {
            return Result.FromError<Sprint>(new SprintClosedError());
        }

        var updateResult = await sprintRepo.Update(id, updates =>
        {
            updates.AddUpdate(s => s.Name, _ => name);
            updates.AddUpdate(s => s.StartDate, _ => startDate);
            updates.AddUpdate(s => s.EndDate, _ => endDate);
            updates.AddUpdate(s => s.Capacity, _ => capacity);
        }, ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<Sprint>(new SprintNotFoundError()),
                UniqueConstraintViolationError => await BuildNameAlreadyExistsError(existing.Data.ProjectId, name, ct),
                _ => Result.FromError<Sprint>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing.Data with
        {
            Name = name,
            StartDate = startDate,
            EndDate = endDate,
            Capacity = capacity,
            UpdatedAt = DateTime.UtcNow,
        });
    }

    public async Task<Result> SoftDeleteSprint(Caller caller, Guid id, CancellationToken ct)
    {
        var existing = await LoadSprint(id, ct);
        if (existing.HasError)
        {
            return existing.Error is SprintNotFoundError
                ? Result.Ok()
                : Result.FromError(existing.Error);
        }

        // A sprint in a project the caller can't see is, to them, already gone too.
        var access = await projectAccess.RequireForDelete(caller, existing.Data.ProjectId, ProjectRole.Contributor, ct);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        if (!access.Data)
        {
            return Result.Ok();
        }

        if (existing.Data.State == SprintState.Closed)
        {
            return Result.FromError(new SprintClosedError());
        }

        var items = await workItemRepo.GetManyByExpression(w => w.SprintId == id, ct);
        if (items.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        if (items.Data.Any())
        {
            return Result.FromError(new SprintHasItemsError());
        }

        var result = await sprintRepo.SoftDelete(id, ct);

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

    public async Task<Result<Sprint>> StartSprint(Caller caller, Guid id, CancellationToken ct)
    {
        var existing = await GetSprintRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<Sprint>(existing.Error);
        }

        if (existing.Data.State != SprintState.Planned)
        {
            return Result.FromError<Sprint>(new SprintNotPlannedError());
        }

        var active = await FindActiveSprint(existing.Data.ProjectId, ct);
        if (active.HasError)
        {
            return Result.FromError<Sprint>(active.Error);
        }

        if (active.Data is { } activeSprintId)
        {
            return Result.FromError<Sprint>(new ActiveSprintExistsError(activeSprintId));
        }

        var now = DateTime.UtcNow;
        var updateResult = await sprintRepo.Update(id, updates =>
        {
            updates.AddUpdate(s => s.State, _ => SprintState.Active);
            updates.AddUpdate(s => s.StartedAt, _ => now);
        }, ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<Sprint>(new SprintNotFoundError()),
                // Another sprint in the project was started between the check above and this update.
                UniqueConstraintViolationError => await BuildActiveSprintExistsError(existing.Data.ProjectId, ct),
                _ => Result.FromError<Sprint>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing.Data with { State = SprintState.Active, StartedAt = now, UpdatedAt = now });
    }

    public async Task<Result<SprintCloseResult>> CloseSprint(Caller caller, Guid id, CancellationToken ct)
    {
        var existing = await GetSprintRequiring(caller, id, ProjectRole.Contributor, ct);
        if (existing.HasError)
        {
            return Result.FromError<SprintCloseResult>(existing.Error);
        }

        var sprint = existing.Data;
        if (sprint.State != SprintState.Active)
        {
            return Result.FromError<SprintCloseResult>(new SprintNotActiveError());
        }

        var projectSprints = await sprintRepo.GetManyByExpression(s => s.ProjectId == sprint.ProjectId && s.State == SprintState.Planned, ct);
        if (projectSprints.HasError)
        {
            return Result.FromError<SprintCloseResult>(new UnexpectedError());
        }

        var next = SprintCarryover.PickNextSprint(projectSprints.Data.Select(s => s.ToCoreModel()));

        var items = await workItemRepo.GetManyByExpression(w => w.SprintId == id, ct);
        if (items.HasError)
        {
            return Result.FromError<SprintCloseResult>(new UnexpectedError());
        }

        var statusIds = items.Data.Select(w => w.StatusId).ToHashSet();
        var statuses = await statusRepo.GetManyByExpression(s => statusIds.Contains(s.Id), ct);
        if (statuses.HasError)
        {
            return Result.FromError<SprintCloseResult>(new UnexpectedError());
        }

        // An item's status can't be deleted while the item uses it, so every status is found here.
        var categoryByStatusId = statuses.Data.ToDictionary(s => s.Id, s => s.Category);
        var plan = SprintCarryover.Plan(
            items.Data.OrderBy(w => w.Number).Select(w => (w.Id, categoryByStatusId[w.StatusId])),
            next?.Id);

        var sprintChange = new RevisionChange(WorkItemRevisionProperty.Sprint, sprint.Id, sprint.Name, next?.Id, next?.Name);
        var now = DateTime.UtcNow;

        var transactionResult = await unitOfWork.RunInTransaction(async () =>
        {
            var closeResult = await sprintRepo.Update(id, updates =>
            {
                updates.AddUpdate(s => s.State, _ => SprintState.Closed);
                updates.AddUpdate(s => s.ClosedAt, _ => now);
            }, ct);

            if (closeResult.HasError)
            {
                return closeResult.Error switch
                {
                    UpdateOperationFailedError => Result.FromError(new SprintNotFoundError()),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            foreach (var itemId in plan.Completed)
            {
                var stintResult = await membershipWriter.CloseOpenStint(itemId, now, SprintExitReason.Completed, ct);
                if (stintResult.HasError)
                {
                    return stintResult;
                }
            }

            foreach (var itemId in plan.CarriedOver)
            {
                var moveResult = await MoveUnfinishedItem(itemId, sprint.Id, next!.Id, SprintExitReason.CarriedOver, sprintChange, caller.UserId, now, ct);
                if (moveResult.HasError)
                {
                    return moveResult;
                }
            }

            foreach (var itemId in plan.ReturnedToBacklog)
            {
                var moveResult = await MoveUnfinishedItem(itemId, sprint.Id, null, SprintExitReason.ReturnedToBacklog, sprintChange, caller.UserId, now, ct);
                if (moveResult.HasError)
                {
                    return moveResult;
                }
            }

            return Result.Ok();
        }, ct);

        if (transactionResult.HasError)
        {
            return Result.FromError<SprintCloseResult>(transactionResult.Error);
        }

        return Result.Ok(new SprintCloseResult(
            sprint with { State = SprintState.Closed, ClosedAt = now, UpdatedAt = now },
            next?.Id,
            plan.Completed,
            plan.CarriedOver,
            plan.ReturnedToBacklog));
    }

    /// <summary>
    /// Moves an unfinished item out of the closing sprint, to <paramref name="nextSprintId"/> or (when null)
    /// the backlog: ends its stint, points the item at its new sprint, opens the carried-over stint, and
    /// records the move in the item's history.
    /// </summary>
    private async Task<Result> MoveUnfinishedItem(
        Guid itemId,
        Guid closingSprintId,
        Guid? nextSprintId,
        SprintExitReason exitReason,
        RevisionChange sprintChange,
        Guid actorId,
        DateTime now,
        CancellationToken ct)
    {
        var stintResult = await membershipWriter.CloseOpenStint(itemId, now, exitReason, ct);
        if (stintResult.HasError)
        {
            return stintResult;
        }

        var updateResult = await workItemRepo.Update(itemId, updates => updates.AddUpdate(w => w.SprintId, _ => nextSprintId), ct);
        if (updateResult.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        if (nextSprintId is not null)
        {
            var openResult = await membershipWriter.OpenStint(nextSprintId.Value, itemId, now, closingSprintId, ct);
            if (openResult.HasError)
            {
                return openResult;
            }
        }

        return await historyWriter.Record(itemId, actorId, WorkItemRevisionKind.Updated, [sprintChange], ct);
    }

    /// <summary>
    /// Checks the project exists and the caller has at least <paramref name="required"/> in it. A missing project
    /// and one the caller can't see both fail with <see cref="ProjectNotFoundError"/>.
    /// </summary>
    private async Task<Result> EnsureProjectAccess(Caller caller, Guid projectId, ProjectRole required, CancellationToken ct)
    {
        var project = await projectRepo.GetById(projectId, ct);

        if (project.HasError)
        {
            return project.Error switch
            {
                EntityNotFoundError<ProjectEntity> => Result.FromError(new ProjectNotFoundError()),
                _ => Result.FromError(new UnexpectedError()),
            };
        }

        return await projectAccess.Require(caller, projectId, required, ct);
    }

    /// <summary>
    /// Loads the sprint, then checks the caller has at least <paramref name="required"/> in its project. A missing
    /// sprint and one in a project the caller can't see both fail with <see cref="SprintNotFoundError"/>.
    /// </summary>
    private async Task<Result<Sprint>> GetSprintRequiring(Caller caller, Guid id, ProjectRole required, CancellationToken ct)
    {
        var sprint = await LoadSprint(id, ct);
        if (sprint.HasError)
        {
            return sprint;
        }

        var access = await projectAccess.Require(caller, sprint.Data.ProjectId, required, ct, new SprintNotFoundError());

        return access.HasError
            ? Result.FromError<Sprint>(access.Error)
            : sprint;
    }

    private async Task<Result<Sprint>> LoadSprint(Guid id, CancellationToken ct)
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

        return Result.Ok(result.Data.ToCoreModel());
    }

    private async Task<Result<Guid?>> FindActiveSprint(Guid projectId, CancellationToken ct)
    {
        var active = await sprintRepo.GetManyByExpression(s => s.ProjectId == projectId && s.State == SprintState.Active, ct);

        return active.HasError
            ? Result.FromError<Guid?>(new UnexpectedError())
            : Result.Ok(active.Data.Select(s => (Guid?)s.Id).FirstOrDefault());
    }

    private async Task<Result<Sprint>> BuildActiveSprintExistsError(Guid projectId, CancellationToken ct)
    {
        var active = await FindActiveSprint(projectId, ct);

        return active is { HasError: false, Data: { } activeSprintId }
            ? Result.FromError<Sprint>(new ActiveSprintExistsError(activeSprintId))
            : Result.FromError<Sprint>(new UnexpectedError());
    }

    private async Task<Result<Sprint>> BuildNameAlreadyExistsError(Guid projectId, string name, CancellationToken ct)
    {
        var existing = await sprintRepo.GetByExpression(s => s.ProjectId == projectId && s.Name == name, ct);

        return existing.HasError
            ? Result.FromError<Sprint>(new UnexpectedError())
            : Result.FromError<Sprint>(new SprintNameAlreadyExistsError(existing.Data.Id));
    }
}
