using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.Services.Abstractions;

using FluentValidation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>Manage work items, the units of work tracked within a project.</summary>
[ApiController]
[Authorize]
[Route("work-items")]
[Produces("application/json")]
public sealed class WorkItemsController(
    IWorkItemsService workItemsService,
    IProjectsService projectsService,
    ICurrentUserResolver currentUserResolver,
    IValidator<CreateWorkItemRequest> createWorkItemValidator,
    IValidator<UpdateWorkItemRequest> updateWorkItemValidator,
    IValidator<TransitionWorkItemStatusRequest> transitionStatusValidator)
    : ControllerBase
{
    /// <summary>Lists work items in the projects the signed-in user can see, optionally filtered. Ordered by status category, then status name.</summary>
    /// <param name="projectId">Only items in this project.</param>
    /// <param name="statusId">Only items with this status.</param>
    /// <param name="assignedToId">Only items assigned to this user.</param>
    /// <param name="typeId">Only items of this type.</param>
    /// <param name="sprintId">Only items currently in this sprint. Can't be combined with <paramref name="backlog"/>.</param>
    /// <param name="backlog">True for only items in the backlog (in no sprint); false for only items in a sprint. Can't be combined with <paramref name="sprintId"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The work items.</response>
    /// <response code="400">Both <c>sprintId</c> and <c>backlog</c> were supplied.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetWorkItemsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetWorkItems(
        [FromQuery] Guid? projectId,
        [FromQuery] Guid? statusId,
        [FromQuery] Guid? assignedToId,
        [FromQuery] Guid? typeId,
        [FromQuery] Guid? sprintId,
        [FromQuery] bool? backlog,
        CancellationToken ct)
    {
        if (sprintId is not null && backlog is not null)
        {
            return BadRequest(ErrorResponses.ValidationError(new Dictionary<string, string>
            {
                [nameof(backlog)] = "Filter by either sprintId or backlog, not both.",
            }));
        }

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.ListWorkItems(caller.Data, projectId, statusId, assignedToId, typeId, sprintId, backlog, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetWorkItemsResponse(await ToResponses(caller.Data, result.Data, ct))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Gets a single work item by id.</summary>
    /// <param name="id">The item's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The work item.</response>
    /// <response code="404">No work item exists with the given id, or the signed-in user can't see its project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GetWorkItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetWorkItem(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.GetWorkItem(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => Ok(await ToResponse(caller.Data, result.Data, ct)),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Creates a new work item. Its number and status are assigned by the server: the status
    /// starts at the type's initial status, and the number is the next one for the project.
    /// </summary>
    /// <param name="request">The item to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="201">The item was created. The response body and <c>Location</c> header describe the new item.</response>
    /// <response code="400">The request failed validation, the type isn't opted into the project, the type has no initial status yet, the parent is invalid, or a field value is invalid.</response>
    /// <response code="403">The signed-in user can see the project but isn't a Contributor there.</response>
    /// <response code="404">No project or parent (that the signed-in user can see), type, or referenced user exists with the given id.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType(typeof(GetWorkItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateWorkItem(CreateWorkItemRequest request, CancellationToken ct)
    {
        await createWorkItemValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var item = request.ToCoreModel(caller.Data.UserId);
        var result = await workItemsService.CreateWorkItem(caller.Data, item, request.ToFieldValues(), ct);

        return result switch
        {
            { HasError: false } => CreatedAtAction(nameof(GetWorkItem), new { id = result.Data.Id }, await ToResponse(caller.Data, result.Data, ct)),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: TplWorkItemNotFoundError } => NotFound(ErrorResponses.TplWorkItemNotFoundError),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: UserNotFoundError } => NotFound(ErrorResponses.ReferencedUserNotFoundError),
            { HasError: true, Error: TypeNotOptedIntoProjectError } => BadRequest(ErrorResponses.TypeNotOptedIntoProjectError),
            { HasError: true, Error: TypeHasNoInitialStatusError } => BadRequest(ErrorResponses.TypeHasNoInitialStatusError),
            { HasError: true, Error: ParentMustBeInSameProjectError } => BadRequest(ErrorResponses.ParentMustBeInSameProjectError),
            { HasError: true, Error: FieldNotInWorkItemTypeError e } => BadRequest(ErrorResponses.FieldNotInWorkItemTypeError(e.FieldId)),
            { HasError: true, Error: FieldValueTypeMismatchError e } => BadRequest(ErrorResponses.FieldValueTypeMismatchError(e.FieldId)),
            { HasError: true, Error: OptionNotValidForFieldError e } => BadRequest(ErrorResponses.OptionNotValidForFieldError(e.FieldId, e.OptionId)),
            { HasError: true, Error: RequiredFieldMissingValueError e } => BadRequest(ErrorResponses.RequiredFieldMissingValueError(e.FieldId)),
            { HasError: true, Error: DuplicateFieldValueError e } => BadRequest(ErrorResponses.DuplicateFieldValueError(e.FieldId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Updates a work item's title, description, points, and assignee. Its status and parent are set separately.</summary>
    /// <param name="id">The item's id.</param>
    /// <param name="request">The new field values.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated work item.</response>
    /// <response code="400">The request failed validation (e.g. a missing title).</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">No work item (that the signed-in user can see) or referenced user exists with the given id.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GetWorkItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateWorkItem(Guid id, UpdateWorkItemRequest request, CancellationToken ct)
    {
        await updateWorkItemValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.UpdateWorkItem(caller.Data, id, request.Title, request.Description, request.Points, request.AssignedToId, ct);

        return result switch
        {
            { HasError: false } => Ok(await ToResponse(caller.Data, result.Data, ct)),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: UserNotFoundError } => NotFound(ErrorResponses.ReferencedUserNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Moves a work item to a new status. The move must be an allowed transition for the item's type.</summary>
    /// <param name="id">The item's id.</param>
    /// <param name="request">The status to move to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated work item.</response>
    /// <response code="400">The request failed validation, or there is no transition from the item's current status to the requested one.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">No work item exists with the given id, or the signed-in user can't see its project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}/status")]
    [ProducesResponseType(typeof(GetWorkItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> TransitionStatus(Guid id, TransitionWorkItemStatusRequest request, CancellationToken ct)
    {
        await transitionStatusValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.TransitionStatus(caller.Data, id, request.StatusId, ct);

        return result switch
        {
            { HasError: false } => Ok(await ToResponse(caller.Data, result.Data, ct)),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: InvalidStatusTransitionError } => BadRequest(ErrorResponses.InvalidStatusTransitionError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Sets a work item's parent, or clears it (top-level) when <c>parentId</c> is null.</summary>
    /// <param name="id">The item's id.</param>
    /// <param name="request">The new parent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated work item.</response>
    /// <response code="400">The item would become its own parent, the parent is in a different project, or the move would create a cycle.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">No work item (that the signed-in user can see) exists with the given id (the item itself or its new parent).</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}/parent")]
    [ProducesResponseType(typeof(GetWorkItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SetParent(Guid id, SetWorkItemParentRequest request, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.SetParent(caller.Data, id, request.ParentId, ct);

        return result switch
        {
            { HasError: false } => Ok(await ToResponse(caller.Data, result.Data, ct)),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: WorkItemCannotBeItsOwnParentError } => BadRequest(ErrorResponses.WorkItemCannotBeItsOwnParentError),
            { HasError: true, Error: ParentMustBeInSameProjectError } => BadRequest(ErrorResponses.ParentMustBeInSameProjectError),
            { HasError: true, Error: ParentCycleDetectedError } => BadRequest(ErrorResponses.ParentCycleDetectedError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Moves a work item into a sprint of its project, or back to the backlog when <c>sprintId</c> is
    /// null. Moving it to the sprint it is already in changes nothing.
    /// </summary>
    /// <param name="id">The item's id.</param>
    /// <param name="request">The sprint to move to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated work item.</response>
    /// <response code="400">The sprint belongs to a different project than the item.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">No work item or sprint (that the signed-in user can see) exists with the given id.</response>
    /// <response code="409">The sprint is closed.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}/sprint")]
    [ProducesResponseType(typeof(GetWorkItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SetSprint(Guid id, SetWorkItemSprintRequest request, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.SetSprint(caller.Data, id, request.SprintId, ct);

        return result switch
        {
            { HasError: false } => Ok(await ToResponse(caller.Data, result.Data, ct)),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: SprintNotFoundError } => NotFound(ErrorResponses.SprintNotFoundError),
            { HasError: true, Error: SprintNotInProjectError } => BadRequest(ErrorResponses.SprintNotInProjectError),
            { HasError: true, Error: SprintClosedError } => Conflict(ErrorResponses.SprintClosedError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deletes a work item. Idempotent: deleting an item that doesn't exist (or was already
    /// deleted) still succeeds. Direct children are orphaned (their parent is cleared) rather than
    /// deleted or blocking this call.
    /// </summary>
    /// <param name="id">The item's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The item is deleted (or was already gone).</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">The item is in a project the signed-in user can't see, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteWorkItem(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await workItemsService.SoftDeleteWorkItem(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    private async Task<GetWorkItemResponse> ToResponse(Caller caller, WorkItem item, CancellationToken ct)
    {
        var projectResult = await projectsService.GetProject(caller, item.ProjectId, ct);
        if (projectResult.HasError)
        {
            throw new UnhandledResultErrorException();
        }

        return item.ToPublicModel(projectResult.Data.Key);
    }

    private async Task<IEnumerable<GetWorkItemResponse>> ToResponses(Caller caller, IEnumerable<WorkItem> items, CancellationToken ct)
    {
        var projectsResult = await projectsService.ListProjects(caller, ct);
        if (projectsResult.HasError)
        {
            throw new UnhandledResultErrorException();
        }

        var projectsById = projectsResult.Data.ToDictionary(p => p.Id);
        return items.Select(i => i.ToPublicModel(projectsById[i.ProjectId].Key));
    }
}
