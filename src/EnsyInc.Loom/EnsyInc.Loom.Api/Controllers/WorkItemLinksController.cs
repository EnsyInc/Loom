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

/// <summary>Manage a work item's links to other work items (e.g. "blocks", "relates to").</summary>
[ApiController]
[Authorize]
[Route("work-items/{workItemId:guid}/links")]
[Produces("application/json")]
public sealed class WorkItemLinksController(
    IWorkItemLinksService linksService,
    ICurrentUserResolver currentUserResolver,
    IValidator<CreateWorkItemLinkRequest> createLinkValidator)
    : ControllerBase
{
    /// <summary>Lists every link the work item is on either end of, each labeled from this item's side.</summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The item's links, oldest first.</response>
    /// <response code="404">No work item exists with the given id.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetWorkItemLinksResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetLinks(Guid workItemId, CancellationToken ct)
    {
        var result = await linksService.ListLinks(workItemId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetWorkItemLinksResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Links this work item (as the source) to another. The other item may be in a different project.</summary>
    /// <param name="workItemId">The source item's id.</param>
    /// <param name="request">The relationship type and the target item.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="201">The link was created, labeled from this item's side.</response>
    /// <response code="400">The request failed validation, or the item would be linked to itself.</response>
    /// <response code="404">The work item, the target work item, or the relationship type doesn't exist.</response>
    /// <response code="409">The two items are already linked with this relationship type (for a symmetric type, in either direction).</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType(typeof(GetWorkItemLinkResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateLink(Guid workItemId, CreateWorkItemLinkRequest request, CancellationToken ct)
    {
        await createLinkValidator.ValidateAndThrowAsync(request, ct);

        var currentUserId = await currentUserResolver.GetCurrentUserId(ct);
        if (currentUserId.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await linksService.CreateLink(workItemId, request.RelationshipTypeId, request.TargetWorkItemId, currentUserId.Data, ct);

        return result switch
        {
            { HasError: false } => Created($"/work-items/{workItemId}/links", result.Data.ToPublicModel()),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: LinkTargetNotFoundError } => NotFound(ErrorResponses.LinkTargetNotFoundError),
            { HasError: true, Error: WorkItemRelTypeNotFoundError } => NotFound(ErrorResponses.WorkItemRelTypeNotFoundError),
            { HasError: true, Error: WorkItemCannotLinkToItselfError } => BadRequest(ErrorResponses.WorkItemCannotLinkToItselfError),
            { HasError: true, Error: WorkItemLinkAlreadyExistsError e } => Conflict(ErrorResponses.WorkItemLinkAlreadyExistsError(e.ExistingLinkId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Removes a link this work item is on either end of. Idempotent: removing a link that doesn't exist (or isn't this item's) still succeeds.</summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="linkId">The link's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The link is removed (or was already gone).</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{linkId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteLink(Guid workItemId, Guid linkId, CancellationToken ct)
    {
        var currentUserId = await currentUserResolver.GetCurrentUserId(ct);
        if (currentUserId.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await linksService.SoftDeleteLink(workItemId, linkId, currentUserId.Data, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
