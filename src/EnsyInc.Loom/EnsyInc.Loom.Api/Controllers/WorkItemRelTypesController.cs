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

/// <summary>Manage relationship types (e.g. "blocks" / "is blocked by"), shared across all projects.</summary>
[ApiController]
[Authorize]
[Route("relationship-types")]
[Produces("application/json")]
public sealed class WorkItemRelTypesController(
    IWorkItemRelTypesService relTypesService,
    ICurrentUserResolver currentUserResolver,
    IValidator<CreateRelationshipTypeRequest> createValidator,
    IValidator<UpdateRelationshipTypeRequest> updateValidator)
    : ControllerBase
{
    /// <summary>Lists all relationship types.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The relationship types.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetRelationshipTypesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetRelationshipTypes(CancellationToken ct)
    {
        var result = await relTypesService.ListRelTypes(ct);

        return result switch
        {
            { HasError: false } => Ok(new GetRelationshipTypesResponse(result.Data.Select(x => x.ToPublicModel()))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Gets a single relationship type by id.</summary>
    /// <param name="id">The type's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The relationship type.</response>
    /// <response code="404">No relationship type exists with the given id.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(GetRelationshipTypeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetRelationshipType(Guid id, CancellationToken ct)
    {
        var result = await relTypesService.GetRelType(id, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: WorkItemRelTypeNotFoundError } => NotFound(ErrorResponses.WorkItemRelTypeNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Creates a new relationship type. Omit <c>inverseName</c> for a symmetric type.</summary>
    /// <param name="request">The relationship type to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="201">The relationship type was created. The response body and <c>Location</c> header describe it.</response>
    /// <response code="400">The request failed validation (e.g. a missing name).</response>
    /// <response code="403">The signed-in user is not a site admin.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="409">A relationship type with this name already exists.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [Authorize(Policy = LoomPolicies.SiteAdmin)]
    [HttpPost]
    [ProducesResponseType(typeof(GetRelationshipTypeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateRelationshipType(CreateRelationshipTypeRequest request, CancellationToken ct)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await relTypesService.CreateRelType(caller.Data, request.ToCoreModel(), ct);

        return result switch
        {
            { HasError: false } => CreatedAtAction(nameof(GetRelationshipType), new { id = result.Data.Id }, result.Data.ToPublicModel()),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: WorkItemRelTypeNameAlreadyExistsError e } => Conflict(ErrorResponses.WorkItemRelTypeNameAlreadyExistsError(e.ExistingRelTypeId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Updates an existing relationship type.</summary>
    /// <param name="id">The type's id.</param>
    /// <param name="request">The new field values.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The updated relationship type.</response>
    /// <response code="400">The request failed validation (e.g. a missing name).</response>
    /// <response code="403">The signed-in user is not a site admin.</response>
    /// <response code="404">No relationship type exists with the given id.</response>
    /// <response code="409">A relationship type with this name already exists, or the update would switch between symmetric and directional while links use the type.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [Authorize(Policy = LoomPolicies.SiteAdmin)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(GetRelationshipTypeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateRelationshipType(Guid id, UpdateRelationshipTypeRequest request, CancellationToken ct)
    {
        await updateValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await relTypesService.UpdateRelType(caller.Data, request.ToCoreModel(id), ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: WorkItemRelTypeNotFoundError } => NotFound(ErrorResponses.WorkItemRelTypeNotFoundError),
            { HasError: true, Error: WorkItemRelTypeNameAlreadyExistsError e } => Conflict(ErrorResponses.WorkItemRelTypeNameAlreadyExistsError(e.ExistingRelTypeId)),
            { HasError: true, Error: WorkItemRelTypeSymmetryLockedError } => Conflict(ErrorResponses.WorkItemRelTypeSymmetryLockedError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Deletes a relationship type. Idempotent: deleting one that doesn't exist (or was already deleted) still succeeds.</summary>
    /// <param name="id">The type's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The relationship type is deleted (or was already gone).</response>
    /// <response code="403">The signed-in user is not a site admin.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="409">The relationship type is used by at least one link.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [Authorize(Policy = LoomPolicies.SiteAdmin)]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteRelationshipType(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await relTypesService.SoftDeleteRelType(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: WorkItemRelTypeInUseError } => Conflict(ErrorResponses.WorkItemRelTypeInUseError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
