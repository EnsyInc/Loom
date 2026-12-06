using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

/// <summary>
/// A project's members and their roles. A project the caller can't see (they aren't a member and aren't a site
/// admin) fails with <see cref="Core.Errors.ProjectNotFoundError"/>, the same as one that doesn't exist.
/// </summary>
public interface IProjectMembersService
{
    /// <summary>Lists the project's members, ordered by name. Needs any role in the project.</summary>
    public Task<Result<IEnumerable<ProjectMemberWithUser>>> ListMembers(Caller caller, Guid projectId, CancellationToken ct);

    /// <summary>
    /// Adds the user to the project with <paramref name="role"/>, or changes their role if they already are a member.
    /// Needs the Admin role (<see cref="Core.Errors.ForbiddenError"/> otherwise). Fails with
    /// <see cref="Core.Errors.UserNotFoundError"/> for an unknown or deleted user, and with
    /// <see cref="Core.Errors.LastProjectAdminError"/> when it would demote the project's last Admin, and with
    /// <see cref="Core.Errors.ConcurrencyConflictError"/> when concurrent changes keep colliding with it.
    /// </summary>
    public Task<Result<ProjectMemberWithUser>> SetMember(Caller caller, Guid projectId, Guid userId, ProjectRole role, CancellationToken ct);

    /// <summary>
    /// Removes the user from the project. Needs the Admin role, except that any member may remove themselves.
    /// Idempotent: removing a user who isn't a member succeeds. Fails with <see cref="Core.Errors.LastProjectAdminError"/>
    /// when it would remove the project's last Admin, and with <see cref="Core.Errors.ConcurrencyConflictError"/> when
    /// concurrent changes keep colliding with it.
    /// </summary>
    public Task<Result> RemoveMember(Caller caller, Guid projectId, Guid userId, CancellationToken ct);
}
