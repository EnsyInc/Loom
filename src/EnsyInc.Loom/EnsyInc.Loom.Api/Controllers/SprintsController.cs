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
/// Manage sprints, the time-boxed iterations of a project that work items are planned into. Any member of the
/// project can read its sprints; Contributors and Admins can change them.
/// </summary>
[ApiController]
[Authorize]
[Route("sprints")]
[Produces("application/json")]
public sealed class SprintsController(
    ISprintsService sprintsService,
    ISprintMembershipService membershipService,
    ICurrentUserResolver currentUserResolver,
    IValidator<CreateSprintRequest> createSprintValidator,
    IValidator<UpdateSprintRequest> updateSprintValidator)
    : ControllerBase
{
    /// <summary>Lists a project's sprints, ordered by start date, then name.</summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The project's sprints.</response>
    /// <response code="404">No project exists with the given id, the signed-in user can't see it, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("/projects/{projectId:guid}/sprints")]
    [ProducesResponseType(typeof(GetSprintsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSprints(Guid projectId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.ListSprints(caller.Data, projectId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetSprintsResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Gets a single sprint by id.</summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The sprint.</response>
    /// <response code="404">No sprint exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GetSprintResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSprint(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.GetSprint(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Creates a new sprint in a project. It starts out planned. Needs the Contributor role on the project.</summary>
    /// <param name="projectId">The project's id.</param>
    /// <param name="request">The sprint to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="201">The sprint was created. The response body and <c>Location</c> header describe the new sprint.</response>
    /// <response code="400">The request failed validation (e.g. a missing name, or an end date before the start date).</response>
    /// <response code="403">The signed-in user can see the project but isn't a Contributor there.</response>
    /// <response code="404">No project exists with the given id, the signed-in user can't see it, or the signed-in user has no matching profile.</response>
    /// <response code="409">A sprint with this name already exists in the project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost("/projects/{projectId:guid}/sprints")]
    [ProducesResponseType(typeof(GetSprintResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateSprint(Guid projectId, CreateSprintRequest request, CancellationToken ct)
    {
        await createSprintValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.CreateSprint(caller.Data, request.ToCoreModel(projectId), ct);

        return result switch
        {
            { HasError: false } => CreatedAtAction(nameof(GetSprint), new { id = result.Data.Id }, result.Data.ToPublicModel()),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: SprintNameAlreadyExistsError e } => Conflict(ErrorResponses.SprintNameAlreadyExistsError(e.ExistingSprintId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Updates a planned or active sprint's name, dates and capacity. A closed sprint can't be changed. Needs the
    /// Contributor role on the sprint's project.
    /// </summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="request">The new field values.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated sprint.</response>
    /// <response code="400">The request failed validation (e.g. a missing name, or an end date before the start date).</response>
    /// <response code="403">The signed-in user can see the sprint's project but isn't a Contributor there.</response>
    /// <response code="404">No sprint exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="409">The sprint is closed, or another sprint in the project already has this name.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GetSprintResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateSprint(Guid id, UpdateSprintRequest request, CancellationToken ct)
    {
        await updateSprintValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.UpdateSprint(caller.Data, id, request.Name, request.StartDate, request.EndDate, request.Capacity, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: SprintClosedError } => Conflict(ErrorResponses.SprintClosedError),
            { HasError: true, Error: SprintNameAlreadyExistsError e } => Conflict(ErrorResponses.SprintNameAlreadyExistsError(e.ExistingSprintId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deletes a planned or active sprint that has no work items in it. Needs the Contributor role on the sprint's
    /// project. Idempotent: deleting one that doesn't exist (or was already deleted) still succeeds, and so does
    /// deleting one in a project the signed-in user can't see, which is left as it is.
    /// </summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The sprint is deleted (or was already gone, or isn't visible to the signed-in user).</response>
    /// <response code="403">The signed-in user can see the sprint's project but isn't a Contributor there.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="409">The sprint is closed, or work items are still in it.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteSprint(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.SoftDeleteSprint(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: SprintClosedError } => Conflict(ErrorResponses.SprintClosedError),
            { HasError: true, Error: SprintHasItemsError } => Conflict(ErrorResponses.SprintHasItemsError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Starts a planned sprint, making it the project's active sprint. Needs the Contributor role on the sprint's project.</summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The started sprint.</response>
    /// <response code="403">The signed-in user can see the sprint's project but isn't a Contributor there.</response>
    /// <response code="404">No sprint exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="409">The sprint is not planned (it is already active or closed), or the project already has an active sprint.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost("{id:guid}/start")]
    [ProducesResponseType(typeof(GetSprintResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> StartSprint(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.StartSprint(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: SprintNotPlannedError } => Conflict(ErrorResponses.SprintNotPlannedError),
            { HasError: true, Error: ActiveSprintExistsError e } => Conflict(ErrorResponses.ActiveSprintExistsError(e.ActiveSprintId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Closes an active sprint. Its done work items stay attached to it; the rest are carried over to
    /// the project's planned sprint with the earliest start date, or go back to the backlog when there
    /// is none. Each moved item records the move in its history. Needs the Contributor role on the
    /// sprint's project.
    /// </summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The closed sprint, and where each of its work items went.</response>
    /// <response code="403">The signed-in user can see the sprint's project but isn't a Contributor there.</response>
    /// <response code="404">No sprint exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="409">The sprint is not active (it is still planned, or already closed).</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(typeof(CloseSprintResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CloseSprint(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await sprintsService.CloseSprint(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: SprintNotActiveError } => Conflict(ErrorResponses.SprintNotActiveError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Lists every stint of a work item in the sprint, current and past, ordered by when it joined.
    /// Items that left (carried over, returned to the backlog or moved out) keep their past stint;
    /// deleted items are left out.
    /// </summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The sprint's work item stints.</response>
    /// <response code="404">No sprint exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}/items")]
    [ProducesResponseType(typeof(GetSprintItemsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSprintItems(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await membershipService.ListSprintItems(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetSprintItemsResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Lists the sprints a work item has been in, one entry per stint, ordered by when it joined.
    /// Stints in sprints that were since deleted are left out.
    /// </summary>
    /// <param name="workItemId">The work item's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The work item's sprint stints.</response>
    /// <response code="404">No work item exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("/work-items/{workItemId:guid}/sprints")]
    [ProducesResponseType(typeof(GetWorkItemSprintsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetWorkItemSprints(Guid workItemId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await membershipService.ListWorkItemSprints(caller.Data, workItemId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetWorkItemSprintsResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Gets the sprint's burndown: for each UTC day from its start date to the day it closed (or,
    /// while it is active, the earlier of its end date and today), the points and items in scope and
    /// how many of them were done at the end of that day, reconstructed from the items' history.
    /// A planned sprint has no days yet.
    /// </summary>
    /// <param name="id">The sprint's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The sprint's burndown.</response>
    /// <response code="404">No sprint exists with the given id, the signed-in user can't see its project, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}/burndown")]
    [ProducesResponseType(typeof(GetSprintBurndownResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSprintBurndown(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await membershipService.GetBurndown(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
