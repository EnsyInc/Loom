using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Api.Validators;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.Services.Abstractions;

using FluentValidation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>Search work items with a structured filter.</summary>
[ApiController]
[Authorize]
[Route("work-items/query")]
[Produces("application/json")]
public sealed class WorkItemQueriesController(
    IWorkItemQueriesService queriesService,
    IProjectsService projectsService,
    ICurrentUserResolver currentUserResolver,
    IValidator<QueryWorkItemsRequest> queryValidator)
    : ControllerBase
{
    /// <summary>
    /// Runs a structured work item query and returns one page of the results. <c>me</c> (in
    /// <c>assignee.me</c> and User-field conditions) stands for the signed-in caller; <c>sprint.active</c>
    /// matches items in the active sprint of their own project. Only items of projects the signed-in user
    /// can see match (every project for a site admin), and the total counts only those.
    /// </summary>
    /// <param name="request">The filter and sort.</param>
    /// <param name="offset">How many matching items to skip. 0 or greater; defaults to 0.</param>
    /// <param name="limit">The most items to return. 1 to 200; defaults to 50.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The page of results, the total number of matches, and any warnings (always empty here: invalid conditions are rejected instead).</response>
    /// <response code="400">The request failed validation: a malformed filter or sort, an invalid offset or limit, or a field condition or sort that doesn't fit its field (unknown field, operator not allowed for its data type, wrong number or format of values, an option of another field, a user that doesn't exist, a MultiOption sort).</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType(typeof(QueryWorkItemsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> QueryWorkItems(
        QueryWorkItemsRequest request,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = QueryPagingValidator.DefaultLimit,
        CancellationToken ct = default)
    {
        await queryValidator.ValidateAndThrowAsync(request, ct);

        var pagingErrors = QueryPagingValidator.Validate(offset, limit);
        if (pagingErrors is not null)
        {
            return BadRequest(ErrorResponses.ValidationError(pagingErrors));
        }

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await queriesService.RunQuery(
            request.Filter.ToCoreModel(),
            request.Sort?.ToCoreModel(),
            scopeProjectId: null,
            caller.Data,
            new QueryPaging(offset, limit),
            InvalidConditionHandling.Reject,
            ct);

        return result switch
        {
            { HasError: false } => Ok(new QueryWorkItemsResponse(await ToResponses(result.Data.Items, ct), result.Data.Total, offset, limit, result.Data.Warnings)),
            { HasError: true, Error: WorkItemQueryInvalidError e } => BadRequest(ErrorResponses.ValidationError(new Dictionary<string, string>(e.Errors))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    private async Task<IEnumerable<GetWorkItemResponse>> ToResponses(IEnumerable<WorkItem> items, CancellationToken ct)
    {
        var itemList = items.ToList();
        var keysResult = await projectsService.GetProjectKeys(itemList.Select(i => i.ProjectId), ct);
        if (keysResult.HasError)
        {
            throw new UnhandledResultErrorException();
        }

        return itemList.Select(i => i.ToPublicModel(keysResult.Data[i.ProjectId])).ToList();
    }
}
