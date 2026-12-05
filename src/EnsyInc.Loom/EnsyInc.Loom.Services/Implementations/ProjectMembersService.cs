using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class ProjectMembersService(
    IProjectRepo projectRepo,
    IProjectMemberRepo memberRepo,
    IUserRepo userRepo,
    IUnitOfWork unitOfWork,
    ProjectAccess projectAccess) : IProjectMembersService
{
    public async Task<Result<IEnumerable<ProjectMemberWithUser>>> ListMembers(Caller caller, Guid projectId, CancellationToken ct)
    {
        var access = await RequireProjectAccess(caller, projectId, ProjectRole.Viewer, ct);
        if (access.HasError)
        {
            return Result.FromError<IEnumerable<ProjectMemberWithUser>>(access.Error);
        }

        var members = await memberRepo.GetManyByExpression(m => m.ProjectId == projectId, ct);
        if (members.HasError)
        {
            return Result.FromError<IEnumerable<ProjectMemberWithUser>>(new UnexpectedError());
        }

        var userIds = members.Data.Select(m => m.UserId).ToHashSet();
        var users = await userRepo.GetManyByExpression(u => userIds.Contains(u.Id), ct);
        if (users.HasError)
        {
            return Result.FromError<IEnumerable<ProjectMemberWithUser>>(new UnexpectedError());
        }

        // Deleting a user deletes their memberships too, so every member's user is found here.
        var userById = users.Data.ToDictionary(u => u.Id, u => u.ToCoreModel());
        var listed = members.Data
            .Where(m => userById.ContainsKey(m.UserId))
            .Select(m => new ProjectMemberWithUser(m.ToCoreModel(), userById[m.UserId]))
            .OrderBy(m => m.User.FirstName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.User.LastName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.User.Email, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.User.Id)
            .ToList();

        return Result.Ok<IEnumerable<ProjectMemberWithUser>>(listed);
    }

    public Task<Result<ProjectMemberWithUser>> SetMember(Caller caller, Guid projectId, Guid userId, ProjectRole role, CancellationToken ct)
        => SetMember(caller, projectId, userId, role, retryOnConcurrentInsert: true, ct);

    private async Task<Result<ProjectMemberWithUser>> SetMember(Caller caller, Guid projectId, Guid userId, ProjectRole role, bool retryOnConcurrentInsert, CancellationToken ct)
    {
        var access = await RequireProjectAccess(caller, projectId, ProjectRole.Admin, ct);
        if (access.HasError)
        {
            return Result.FromError<ProjectMemberWithUser>(access.Error);
        }

        var user = await userRepo.GetById(userId, ct);
        if (user.HasError)
        {
            return user.Error switch
            {
                EntityNotFoundError<UserEntity> => Result.FromError<ProjectMemberWithUser>(new UserNotFoundError()),
                _ => Result.FromError<ProjectMemberWithUser>(new UnexpectedError()),
            };
        }

        var existing = await memberRepo.GetByExpression(m => m.ProjectId == projectId && m.UserId == userId, ct);
        if (existing.HasError)
        {
            if (existing.Error is not EntityNotFoundError<ProjectMemberEntity>)
            {
                return Result.FromError<ProjectMemberWithUser>(new UnexpectedError());
            }

            var member = new ProjectMember { ProjectId = projectId, UserId = userId, Role = role };
            var insert = await memberRepo.Insert(member.ToEntityModel(), ct);
            if (insert.HasError)
            {
                // A concurrent request added the same user first: apply the role to their membership instead.
                return insert.Error is UniqueConstraintViolationError && retryOnConcurrentInsert
                    ? await SetMember(caller, projectId, userId, role, retryOnConcurrentInsert: false, ct)
                    : Result.FromError<ProjectMemberWithUser>(new UnexpectedError());
            }

            return Result.Ok(new ProjectMemberWithUser(insert.Data.ToCoreModel(), user.Data.ToCoreModel()));
        }

        var current = existing.Data.ToCoreModel();
        if (current.Role == role)
        {
            return Result.Ok(new ProjectMemberWithUser(current, user.Data.ToCoreModel()));
        }

        var changed = await GuardLastAdmin(projectId, current, async () =>
        {
            var update = await memberRepo.Update(current.Id, updates => updates.AddUpdate(m => m.Role, _ => role), ct);
            return update.HasError ? Result.FromError(new UnexpectedError()) : Result.Ok();
        }, ct);
        if (changed.HasError)
        {
            return Result.FromError<ProjectMemberWithUser>(changed.Error);
        }

        return Result.Ok(new ProjectMemberWithUser(current with { Role = role, UpdatedAt = DateTime.UtcNow }, user.Data.ToCoreModel()));
    }

    public async Task<Result> RemoveMember(Caller caller, Guid projectId, Guid userId, CancellationToken ct)
    {
        // Removing from a project that doesn't exist, or that the caller can't see (to them it doesn't exist either),
        // has nothing to remove (deletes are idempotent).
        var project = await EnsureProjectExists(projectId, ct);
        if (project.HasError)
        {
            return project.Error is ProjectNotFoundError ? Result.Ok() : project;
        }

        var role = await projectAccess.GetEffectiveRole(caller, projectId, ct);
        if (role.HasError)
        {
            return Result.FromError(role.Error);
        }

        // Any member may leave a project; removing someone else takes the Admin role.
        var required = caller.UserId == userId ? ProjectRole.Viewer : ProjectRole.Admin;
        var access = ProjectAccess.CheckDelete(role.Data, required);
        if (access.HasError)
        {
            return Result.FromError(access.Error);
        }

        if (!access.Data)
        {
            return Result.Ok();
        }

        var existing = await memberRepo.GetByExpression(m => m.ProjectId == projectId && m.UserId == userId, ct);
        if (existing.HasError)
        {
            return existing.Error is EntityNotFoundError<ProjectMemberEntity>
                ? Result.Ok()
                : Result.FromError(new UnexpectedError());
        }

        return await GuardLastAdmin(projectId, existing.Data.ToCoreModel(), async () =>
        {
            var delete = await memberRepo.SoftDelete(existing.Data.Id, ct);

            return delete.HasError && delete.Error is not DeleteOperationFailedError
                ? Result.FromError(new UnexpectedError())
                : Result.Ok();
        }, ct);
    }

    /// <summary>
    /// Runs <paramref name="write"/>, which demotes or removes <paramref name="membership"/>. If that is an Admin
    /// membership, the write only happens if the project has another Admin, and the check and the write run in one
    /// serializable transaction so two concurrent demotions of the last two Admins can't both pass the check. (The
    /// loser deadlocks; the unit of work reruns it, and its check then fails with <see cref="LastProjectAdminError"/>.)
    /// </summary>
    private async Task<Result> GuardLastAdmin(Guid projectId, ProjectMember membership, Func<Task<Result>> write, CancellationToken ct)
    {
        if (membership.Role != ProjectRole.Admin)
        {
            return await write();
        }

        return await unitOfWork.RunInSerializableTransaction(async () =>
        {
            var guard = await EnsureAnotherAdmin(projectId, membership.Id, ct);
            return guard.HasError ? guard : await write();
        }, ct);
    }

    /// <summary>Fails with <see cref="LastProjectAdminError"/> unless the project has an Admin other than membership <paramref name="membershipId"/>.</summary>
    private async Task<Result> EnsureAnotherAdmin(Guid projectId, Guid membershipId, CancellationToken ct)
    {
        var admins = await memberRepo.GetManyByExpression(m => m.ProjectId == projectId && m.Role == ProjectRole.Admin && m.Id != membershipId, ct);

        if (admins.HasError)
        {
            return Result.FromError(new UnexpectedError());
        }

        return admins.Data.Any()
            ? Result.Ok()
            : Result.FromError(new LastProjectAdminError());
    }

    private async Task<Result> RequireProjectAccess(Caller caller, Guid projectId, ProjectRole required, CancellationToken ct)
    {
        var project = await EnsureProjectExists(projectId, ct);

        return project.HasError
            ? project
            : await projectAccess.Require(caller, projectId, required, ct);
    }

    private async Task<Result> EnsureProjectExists(Guid projectId, CancellationToken ct)
    {
        var project = await projectRepo.GetById(projectId, ct);

        if (project.HasError)
        {
            return project.Error is EntityNotFoundError<ProjectEntity>
                ? Result.FromError(new ProjectNotFoundError())
                : Result.FromError(new UnexpectedError());
        }

        return Result.Ok();
    }
}
