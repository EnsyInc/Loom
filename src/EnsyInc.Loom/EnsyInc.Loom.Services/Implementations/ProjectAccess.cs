using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

/// <summary>
/// The one place that decides what a <see cref="Caller"/> may do in a project. Site admins are treated as an Admin
/// of every project; anyone else has the role of their <c>ProjectMember</c> row, or none (the project is invisible).
/// <para>
/// None of these methods check that the project exists: a caller who isn't a site admin can only be a member of a
/// live project (deleting a project deletes its memberships), but a site admin "sees" any id. So load the resource
/// first (the project, or the work item / sprint whose <c>ProjectId</c> you then pass in) and return its NotFound
/// when it is missing, then check access.
/// </para>
/// </summary>
internal sealed class ProjectAccess(IProjectMemberRepo memberRepo)
{
    /// <summary>
    /// The caller's effective role in the project: <see cref="ProjectRole.Admin"/> for a site admin, their
    /// membership's role otherwise, or null when they aren't a member (so they can't see the project).
    /// </summary>
    public async Task<Result<ProjectRole?>> GetEffectiveRole(Caller caller, Guid projectId, CancellationToken ct)
    {
        if (caller.IsSiteAdmin)
        {
            return Result.Ok<ProjectRole?>(ProjectRole.Admin);
        }

        var membership = await memberRepo.GetByExpression(m => m.ProjectId == projectId && m.UserId == caller.UserId, ct);

        if (membership.HasError)
        {
            return membership.Error is EntityNotFoundError<ProjectMemberEntity>
                ? Result.Ok<ProjectRole?>(null)
                : Result.FromError<ProjectRole?>(new UnexpectedError());
        }

        return Result.Ok<ProjectRole?>(membership.Data.Role);
    }

    /// <summary>Succeeds if the caller can see the project (any role); otherwise fails with <paramref name="notFound"/> (default <see cref="ProjectNotFoundError"/>).</summary>
    public Task<Result> RequireView(Caller caller, Guid projectId, CancellationToken ct, Error? notFound = null)
        => Require(caller, projectId, ProjectRole.Viewer, ct, notFound);

    /// <summary>Succeeds if the caller is at least a Contributor; 403 (<see cref="ForbiddenError"/>) for a Viewer, <paramref name="notFound"/> for a non-member.</summary>
    public Task<Result> RequireContribute(Caller caller, Guid projectId, CancellationToken ct, Error? notFound = null)
        => Require(caller, projectId, ProjectRole.Contributor, ct, notFound);

    /// <summary>Succeeds if the caller is an Admin of the project (or a site admin); 403 for a lower role, <paramref name="notFound"/> for a non-member.</summary>
    public Task<Result> RequireAdmin(Caller caller, Guid projectId, CancellationToken ct, Error? notFound = null)
        => Require(caller, projectId, ProjectRole.Admin, ct, notFound);

    /// <summary>Succeeds if the caller's role in the project is at least <paramref name="required"/>; see <see cref="Check"/>.</summary>
    public async Task<Result> Require(Caller caller, Guid projectId, ProjectRole required, CancellationToken ct, Error? notFound = null)
    {
        var role = await GetEffectiveRole(caller, projectId, ct);

        return role.HasError
            ? Result.FromError(role.Error)
            : Check(role.Data, required, notFound);
    }

    /// <summary>
    /// The check for an idempotent delete, where deleting something that isn't there succeeds: see <see cref="CheckDelete"/>.
    /// </summary>
    public async Task<Result<bool>> RequireForDelete(Caller caller, Guid projectId, ProjectRole required, CancellationToken ct)
    {
        var role = await GetEffectiveRole(caller, projectId, ct);

        return role.HasError
            ? Result.FromError<bool>(role.Error)
            : CheckDelete(role.Data, required);
    }

    /// <summary>
    /// The role → action rule for an idempotent delete: true (go ahead) for a role at least <paramref name="required"/>;
    /// <see cref="ForbiddenError"/> for a lower role; and false (do nothing, report success) when the caller isn't a
    /// member. To someone who can't see the project its contents don't exist, and deleting what doesn't exist succeeds,
    /// so they get the same answer as for a missing target and its existence isn't leaked.
    /// </summary>
    public static Result<bool> CheckDelete(ProjectRole? role, ProjectRole required)
    {
        if (role is null)
        {
            return Result.Ok(false);
        }

        return role.Value >= required
            ? Result.Ok(true)
            : Result.FromError<bool>(new ForbiddenError());
    }

    /// <summary>
    /// Which projects the caller can see: every project for a site admin (<see cref="ProjectVisibility.IsUnrestricted"/>),
    /// otherwise the ones they are a member of. For filtering lists and queries.
    /// </summary>
    public async Task<Result<ProjectVisibility>> GetVisibleProjects(Caller caller, CancellationToken ct)
    {
        if (caller.IsSiteAdmin)
        {
            return Result.Ok(ProjectVisibility.All);
        }

        var memberships = await memberRepo.GetManyByExpression(m => m.UserId == caller.UserId, ct);

        return memberships.HasError
            ? Result.FromError<ProjectVisibility>(new UnexpectedError())
            : Result.Ok(ProjectVisibility.Only(memberships.Data.Select(m => m.ProjectId)));
    }

    /// <summary>
    /// The role → action rule: no role (not a member) fails with <paramref name="notFound"/> (default
    /// <see cref="ProjectNotFoundError"/>) so the project's existence isn't leaked; a role below
    /// <paramref name="required"/> fails with <see cref="ForbiddenError"/>; otherwise succeeds.
    /// </summary>
    public static Result Check(ProjectRole? role, ProjectRole required, Error? notFound = null)
    {
        if (role is null)
        {
            return Result.FromError(notFound ?? new ProjectNotFoundError());
        }

        return role.Value >= required
            ? Result.Ok()
            : Result.FromError(new ForbiddenError());
    }
}

/// <summary>The set of projects a caller can see.</summary>
internal sealed class ProjectVisibility
{
    /// <summary>Every project (a site admin).</summary>
    public static readonly ProjectVisibility All = new(isUnrestricted: true, new HashSet<Guid>());

    private ProjectVisibility(bool isUnrestricted, IReadOnlySet<Guid> projectIds)
    {
        IsUnrestricted = isUnrestricted;
        ProjectIds = projectIds;
    }

    /// <summary>Whether the caller can see every project; <see cref="ProjectIds"/> is empty then.</summary>
    public bool IsUnrestricted { get; }

    /// <summary>The projects the caller can see, when not <see cref="IsUnrestricted"/>.</summary>
    public IReadOnlySet<Guid> ProjectIds { get; }

    /// <summary>Only the given projects.</summary>
    public static ProjectVisibility Only(IEnumerable<Guid> projectIds) => new(isUnrestricted: false, projectIds.ToHashSet());

    public bool CanSee(Guid projectId) => IsUnrestricted || ProjectIds.Contains(projectId);
}
