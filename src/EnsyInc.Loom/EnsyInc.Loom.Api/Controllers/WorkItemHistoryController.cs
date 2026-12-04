using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Services.Abstractions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>Read a work item's change history: who changed what, and when.</summary>
[ApiController]
[Authorize]
[Route("work-items/{workItemId:guid}/history")]
[Produces("application/json")]
public sealed class WorkItemHistoryController(
    IWorkItemHistoryService historyService,
    ICurrentUserResolver currentUserResolver)
    : ControllerBase
{
    /// <summary>
    /// Lists the work item's revisions, oldest first. Any member of the item's project can read them. A deleted
    /// item's history stays readable, and an item created before history was recorded has an empty one.
    /// </summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The item's revisions, oldest first.</response>
    /// <response code="404">No work item exists with the given id, and none with recorded history was deleted; or the signed-in user can't see its project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetWorkItemHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetHistory(Guid workItemId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await historyService.GetHistory(caller.Data, workItemId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetWorkItemHistoryResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
