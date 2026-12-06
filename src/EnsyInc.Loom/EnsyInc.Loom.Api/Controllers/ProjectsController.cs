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

/// <summary>Manage projects, the containers for work items.</summary>
[ApiController]
[Authorize]
[Route("projects")]
[Produces("application/json")]
public sealed class ProjectsController(
    IProjectsService projectsService,
    ICurrentUserResolver currentUserResolver,
    IValidator<CreateProjectRequest> createProjectValidator,
    IValidator<UpdateProjectRequest> updateProjectValidator)
    : ControllerBase
{
    /// <summary>Lists the projects the signed-in user can see: all of them for a site admin, otherwise the ones they are a member of.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The projects.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetProjectsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetProjects(CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectsService.ListProjects(caller.Data, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetProjectsResponse(result.Data.Select(x => x.ToPublicModel()))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Gets a single project by id.</summary>
    /// <param name="id">The project's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The project.</response>
    /// <response code="404">No project exists with the given id, or the signed-in user can't see it.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GetProjectResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetProject(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectsService.GetProject(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Creates a new project. The signed-in user becomes its Admin member.</summary>
    /// <param name="request">The project to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="201">The project was created. The response body and <c>Location</c> header describe the new project.</response>
    /// <response code="400">The request failed validation (e.g. a missing name or key).</response>
    /// <response code="409">A project with this key already exists.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType(typeof(GetProjectResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateProject(CreateProjectRequest request, CancellationToken ct)
    {
        await createProjectValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var project = request.ToCoreModel();
        var result = await projectsService.CreateProject(caller.Data, project, ct);

        return result switch
        {
            { HasError: false } => CreatedAtAction(nameof(GetProject), new { id = result.Data.Id }, result.Data.ToPublicModel()),
            { HasError: true, Error: ProjectKeyAlreadyExistsError e } => Conflict(ErrorResponses.ProjectKeyAlreadyExistsError(e.ExistingProjectId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Updates an existing project's name. Its key is immutable after creation. Project Admins only.</summary>
    /// <param name="id">The project's id.</param>
    /// <param name="request">The new field values.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated project.</response>
    /// <response code="400">The request failed validation (e.g. a missing name).</response>
    /// <response code="403">The signed-in user is a member of the project but not an Admin.</response>
    /// <response code="404">No project exists with the given id, or the signed-in user can't see it.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GetProjectResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateProject(Guid id, UpdateProjectRequest request, CancellationToken ct)
    {
        await updateProjectValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectsService.UpdateProject(caller.Data, id, request.Name, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deletes a project. Project Admins only. Idempotent: deleting a project that doesn't exist still succeeds, and
    /// so does deleting one the signed-in user can't see, which is left as it is.
    /// </summary>
    /// <param name="id">The project's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The project is deleted (or was already gone, or isn't visible to the signed-in user).</response>
    /// <response code="403">The signed-in user is a member of the project but not an Admin.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteProject(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await projectsService.SoftDeleteProject(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
