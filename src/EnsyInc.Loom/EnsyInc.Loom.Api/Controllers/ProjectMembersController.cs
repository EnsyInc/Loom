using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Services.Abstractions;

using FluentValidation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>
/// Manage who can access a project, and with which role: Viewers read, Contributors also change work items and
/// sprints, Admins also manage the project and its members. A project is visible only to its members and site
/// admins; to anyone else it doesn't exist (404).
/// </summary>
[ApiController]
[Authorize]
[Route("projects/{projectId:guid}/members")]
[Produces("application/json")]
public sealed class ProjectMembersController(
    IProjectMembersService membersService,
    ICurrentUserResolver currentUserResolver,
    IValidator<SetProjectMemberRequest> setMemberValidator)
    : ControllerBase
{
    /// <summary>Lists a project's members, ordered by name. Any member can list them.</summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The project's members.</response>
    /// <response code="404">No project exists with the given id, or the signed-in user can't see it.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetProjectMembersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetMembers(Guid projectId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await membersService.ListMembers(caller.Data, projectId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetProjectMembersResponse(result.Data.Select(m => m.ToPublicModel()))),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Adds a user to the project with the given role, or changes the role of an existing member. Project Admins only.
    /// </summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="userId">The user's id.</param>
    /// <param name="request">The member's role.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The member, with their new role.</response>
    /// <response code="400">The request failed validation (e.g. an unknown role).</response>
    /// <response code="403">The signed-in user is a member of the project but not an Admin.</response>
    /// <response code="404">No project exists with the given id (or the signed-in user can't see it), or no user exists with the given id.</response>
    /// <response code="409">The change would demote the project's last Admin.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{userId:guid}")]
    [ProducesResponseType(typeof(GetProjectMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SetMember(Guid projectId, Guid userId, SetProjectMemberRequest request, CancellationToken ct)
    {
        await setMemberValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await membersService.SetMember(caller.Data, projectId, userId, request.Role, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: UserNotFoundError } => NotFound(ErrorResponses.ReferencedUserNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: LastProjectAdminError } => Conflict(ErrorResponses.LastProjectAdminError),
            { HasError: true, Error: ConcurrencyConflictError } => Conflict(ErrorResponses.ConcurrencyConflictError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Removes a user from the project. Project Admins only, except that any member may remove themselves.
    /// Idempotent: removing a user who isn't a member still succeeds, and so does removing from a project that doesn't
    /// exist or that the signed-in user can't see, which is left as it is.
    /// </summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="userId">The user's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The user is no longer a member of the project (or the project is gone, or isn't visible to the signed-in user).</response>
    /// <response code="403">The signed-in user is a member of the project but not an Admin, and is removing someone else.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="409">The change would remove the project's last Admin.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RemoveMember(Guid projectId, Guid userId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await membersService.RemoveMember(caller.Data, projectId, userId, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: LastProjectAdminError } => Conflict(ErrorResponses.LastProjectAdminError),
            { HasError: true, Error: ConcurrencyConflictError } => Conflict(ErrorResponses.ConcurrencyConflictError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
