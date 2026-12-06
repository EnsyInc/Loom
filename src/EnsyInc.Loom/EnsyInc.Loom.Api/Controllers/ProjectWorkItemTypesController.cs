using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Services.Abstractions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>Manage which work item types a project has opted into.</summary>
[ApiController]
[Authorize]
[Route("projects/{projectId:guid}/work-item-types")]
[Produces("application/json")]
public sealed class ProjectWorkItemTypesController(
    IProjectWorkItemTypesService projectTypesService,
    ICurrentUserResolver currentUserResolver)
    : ControllerBase
{
    /// <summary>Lists the work item types a project has opted into. Any member of the project can list them.</summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The project's work item types.</response>
    /// <response code="404">The signed-in user can't see the project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetProjectWorkItemTypesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetTypesForProject(Guid projectId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectTypesService.ListTypesForProject(caller.Data, projectId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetProjectWorkItemTypesResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Lists the projects that have opted into a work item type, among those the signed-in user can see.</summary>
    /// <param name="typeId">The type's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The type's projects.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("/work-item-types/{typeId:guid}/projects")]
    [ProducesResponseType(typeof(GetWorkItemTypeProjectsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetProjectsForType(Guid typeId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectTypesService.ListProjectsForType(caller.Data, typeId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetWorkItemTypeProjectsResponse(result.Data.Select(x => x.ToPublicModel()))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Opts a project into a work item type. Project Admins only. Idempotent: opting into a type the project
    /// already uses still succeeds.
    /// </summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="typeId">The type's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The project now uses the type.</response>
    /// <response code="403">The signed-in user is a member of the project but not an Admin.</response>
    /// <response code="404">No project (that the signed-in user can see) or work item type exists with the given id.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{typeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> OptIn(Guid projectId, Guid typeId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectTypesService.OptIn(caller.Data, projectId, typeId, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: TplWorkItemNotFoundError } => NotFound(ErrorResponses.TplWorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Opts a project out of a work item type. Project Admins only. Idempotent: opting out of a type the project
    /// doesn't use still succeeds, and so does opting out a project that doesn't exist or that the signed-in user can't
    /// see, which is left as it is.
    /// </summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="typeId">The type's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The project no longer uses the type (or already didn't, or the project is gone or isn't visible to the signed-in user).</response>
    /// <response code="403">The signed-in user is a member of the project but not an Admin.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="409">The project still has work items of this type.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{typeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> OptOut(Guid projectId, Guid typeId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectTypesService.OptOut(caller.Data, projectId, typeId, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: TypeInUseInProjectError } => Conflict(ErrorResponses.TypeInUseInProjectError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
