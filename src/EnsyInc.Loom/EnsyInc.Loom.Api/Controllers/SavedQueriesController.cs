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

/// <summary>
/// Manage saved work item queries. A saved query belongs to the user who created it and is private to
/// them unless shared; shared ones are visible to every signed-in user, but only the owner can change or
/// delete them. Another user's private query is reported as not found.
/// </summary>
[ApiController]
[Authorize]
[Route("saved-queries")]
[Produces("application/json")]
public sealed class SavedQueriesController(
    ISavedQueriesService savedQueriesService,
    IProjectsService projectsService,
    ICurrentUserResolver currentUserResolver,
    IValidator<SaveQueryRequest> saveQueryValidator)
    : ControllerBase
{
    /// <summary>Lists the signed-in user's own saved queries and everyone's shared ones, ordered by name.</summary>
    /// <param name="projectId">Only queries tied to this project.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The saved queries.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetSavedQueriesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSavedQueries([FromQuery] Guid? projectId, CancellationToken ct)
    {
        var currentUserId = await currentUserResolver.GetCurrentUserId(ct);
        if (currentUserId.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await savedQueriesService.ListSavedQueries(currentUserId.Data, projectId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetSavedQueriesResponse(result.Data.Select(q => q.ToPublicModel(currentUserId.Data)))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Gets a saved query the signed-in user owns, or a shared one.</summary>
    /// <param name="id">The saved query's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The saved query.</response>
    /// <response code="404">No saved query with the given id is visible to the signed-in user, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GetSavedQueryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSavedQuery(Guid id, CancellationToken ct)
    {
        var currentUserId = await currentUserResolver.GetCurrentUserId(ct);
        if (currentUserId.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await savedQueriesService.GetSavedQuery(id, currentUserId.Data, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel(currentUserId.Data)),
            { HasError: true, Error: SavedQueryNotFoundError } => NotFound(ErrorResponses.SavedQueryNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Saves a new query, owned by the signed-in user. Its filter and sort are validated as for <c>POST /work-items/query</c>.</summary>
    /// <param name="request">The query to save.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="201">The query was saved. The response body and <c>Location</c> header describe it.</response>
    /// <response code="400">The request failed validation: a missing or too long name, or a filter or sort that doesn't validate.</response>
    /// <response code="404">No project exists with the given project id, the signed-in user can't see it, or the signed-in user has no matching profile.</response>
    /// <response code="409">The signed-in user already has a saved query with this name.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType(typeof(GetSavedQueryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateSavedQuery(SaveQueryRequest request, CancellationToken ct)
    {
        await saveQueryValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await savedQueriesService.CreateSavedQuery(caller.Data, request.ToCoreModel(caller.Data.UserId), ct);

        return result switch
        {
            { HasError: false } => CreatedAtAction(nameof(GetSavedQuery), new { id = result.Data.Id }, result.Data.ToPublicModel(caller.Data.UserId)),
            { HasError: true, Error: WorkItemQueryInvalidError e } => BadRequest(ErrorResponses.ValidationError(new Dictionary<string, string>(e.Errors))),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: SavedQueryNameAlreadyExistsError e } => Conflict(ErrorResponses.SavedQueryNameAlreadyExistsError(e.ExistingSavedQueryId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Replaces a saved query's name, project, sharing, filter and sort. Only its owner can do this.</summary>
    /// <param name="id">The saved query's id.</param>
    /// <param name="request">The new values.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated saved query.</response>
    /// <response code="400">The request failed validation: a missing or too long name, or a filter or sort that doesn't validate.</response>
    /// <response code="403">The saved query is shared but owned by someone else.</response>
    /// <response code="404">No saved query with the given id is visible to the signed-in user, no project exists with the given project id or the signed-in user can't see it, or the signed-in user has no matching profile.</response>
    /// <response code="409">The signed-in user already has another saved query with this name.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GetSavedQueryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateSavedQuery(Guid id, SaveQueryRequest request, CancellationToken ct)
    {
        await saveQueryValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await savedQueriesService.UpdateSavedQuery(
            id,
            caller.Data,
            request.Name,
            request.ProjectId,
            request.IsShared,
            request.Filter.ToCoreModel(),
            request.Sort?.ToCoreModel(),
            ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel(caller.Data.UserId)),
            { HasError: true, Error: SavedQueryNotFoundError } => NotFound(ErrorResponses.SavedQueryNotFoundError),
            { HasError: true, Error: SavedQueryNotOwnerError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.SavedQueryNotOwnerError),
            { HasError: true, Error: WorkItemQueryInvalidError e } => BadRequest(ErrorResponses.ValidationError(new Dictionary<string, string>(e.Errors))),
            { HasError: true, Error: ProjectNotFoundError } => NotFound(ErrorResponses.ProjectNotFoundError),
            { HasError: true, Error: SavedQueryNameAlreadyExistsError e } => Conflict(ErrorResponses.SavedQueryNameAlreadyExistsError(e.ExistingSavedQueryId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deletes a saved query. Only its owner can do this. Idempotent: deleting one that doesn't exist, was
    /// already deleted, or is another user's private query still succeeds.
    /// </summary>
    /// <param name="id">The saved query's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The saved query is deleted (or was already gone).</response>
    /// <response code="403">The saved query is shared but owned by someone else.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteSavedQuery(Guid id, CancellationToken ct)
    {
        var currentUserId = await currentUserResolver.GetCurrentUserId(ct);
        if (currentUserId.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await savedQueriesService.SoftDeleteSavedQuery(id, currentUserId.Data, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: SavedQueryNotOwnerError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.SavedQueryNotOwnerError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Runs a saved query as the signed-in user (so <c>me</c> stands for them, not the owner) and returns one
    /// page of the results. Only items of projects the signed-in user can see match, so a shared query can give
    /// different users different results. A query tied to a project only matches that project's items. A condition that no
    /// longer validates (e.g. its field or an option it names was deleted since) matches nothing, and a sort
    /// that no longer validates falls back to the default order; each adds a warning.
    /// </summary>
    /// <param name="id">The saved query's id.</param>
    /// <param name="offset">How many matching items to skip. 0 or greater; defaults to 0.</param>
    /// <param name="limit">The most items to return. 1 to 200; defaults to 50.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The page of results, the total number of matches, and any warnings.</response>
    /// <response code="400">An invalid offset or limit.</response>
    /// <response code="404">No saved query with the given id is visible to the signed-in user, or the signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}/results")]
    [ProducesResponseType(typeof(QueryWorkItemsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetSavedQueryResults(
        Guid id,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = QueryPagingValidator.DefaultLimit,
        CancellationToken ct = default)
    {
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

        var result = await savedQueriesService.RunSavedQuery(id, caller.Data, new QueryPaging(offset, limit), ct);

        return result switch
        {
            { HasError: false } => Ok(new QueryWorkItemsResponse(await ToResponses(result.Data.Items, ct), result.Data.Total, offset, limit, result.Data.Warnings)),
            { HasError: true, Error: SavedQueryNotFoundError } => NotFound(ErrorResponses.SavedQueryNotFoundError),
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
