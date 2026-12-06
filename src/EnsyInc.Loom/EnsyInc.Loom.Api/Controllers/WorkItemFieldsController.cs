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

/// <summary>Manage a work item's custom field values.</summary>
[ApiController]
[Authorize]
[Route("work-items/{workItemId:guid}/fields")]
[Produces("application/json")]
public sealed class WorkItemFieldsController(
    IWorkItemFieldsService fieldsService,
    ICurrentUserResolver currentUserResolver,
    IValidator<SetWorkItemFieldValueRequest> setFieldValueValidator)
    : ControllerBase
{
    /// <summary>Lists a work item's custom field values. Any member of the item's project can list them.</summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The item's field values.</response>
    /// <response code="404">No work item exists with the given id, or the signed-in user can't see its project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetWorkItemFieldValuesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetFieldValues(Guid workItemId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await fieldsService.ListFieldValues(caller.Data, workItemId, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetWorkItemFieldValuesResponse(result.Data.Select(x => x.ToPublicModel()))),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Sets a non-MultiOption field's value (upsert). MultiOption fields use the dedicated options
    /// endpoints below instead, since they store one row per selected option.
    /// </summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="fieldId">The field's id. Must belong to the item's type.</param>
    /// <param name="request">The value to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The field's value.</response>
    /// <response code="400">The request failed validation, the field doesn't belong to the item's type, the value doesn't match the field's data type, or the option doesn't belong to the field.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">No work item exists with the given id, or the signed-in user can't see its project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{fieldId:guid}")]
    [ProducesResponseType(typeof(GetWorkItemFieldValueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SetFieldValue(Guid workItemId, Guid fieldId, SetWorkItemFieldValueRequest request, CancellationToken ct)
    {
        await setFieldValueValidator.ValidateAndThrowAsync(request, ct);

        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var value = request.ToCoreModel(workItemId, fieldId);
        var result = await fieldsService.SetFieldValue(caller.Data, value, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: FieldNotInWorkItemTypeError e } => BadRequest(ErrorResponses.FieldNotInWorkItemTypeError(e.FieldId)),
            { HasError: true, Error: FieldValueTypeMismatchError e } => BadRequest(ErrorResponses.FieldValueTypeMismatchError(e.FieldId)),
            { HasError: true, Error: OptionNotValidForFieldError e } => BadRequest(ErrorResponses.OptionNotValidForFieldError(e.FieldId, e.OptionId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Clears a non-MultiOption field's value. Idempotent: clearing a field that has no value still succeeds, and so
    /// does clearing one on an item that doesn't exist or is in a project the signed-in user can't see, which is left as it is.
    /// </summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="fieldId">The field's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The value is cleared (or already was, or the item is gone or isn't visible to the signed-in user).</response>
    /// <response code="400">The field doesn't belong to the item's type, is a MultiOption field - remove its options individually instead - or it is required, so its value can't be cleared.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{fieldId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteFieldValue(Guid workItemId, Guid fieldId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await fieldsService.DeleteFieldValue(caller.Data, workItemId, fieldId, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: FieldNotInWorkItemTypeError e } => BadRequest(ErrorResponses.FieldNotInWorkItemTypeError(e.FieldId)),
            { HasError: true, Error: FieldValueTypeMismatchError e } => BadRequest(ErrorResponses.FieldValueTypeMismatchError(e.FieldId)),
            { HasError: true, Error: RequiredFieldCannotBeClearedError e } => BadRequest(ErrorResponses.RequiredFieldCannotBeClearedError(e.FieldId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>Selects an option on a MultiOption field. Idempotent: selecting an already-selected option still succeeds.</summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="fieldId">The field's id. Must be a MultiOption field belonging to the item's type.</param>
    /// <param name="optionId">The option to select. Must belong to the field.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The field value row for the selected option.</response>
    /// <response code="400">The field doesn't belong to the item's type, isn't a MultiOption field, or the option doesn't belong to the field.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">No work item exists with the given id, or the signed-in user can't see its project.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{fieldId:guid}/options/{optionId:guid}")]
    [ProducesResponseType(typeof(GetWorkItemFieldValueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> AddMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await fieldsService.AddMultiOptionValue(caller.Data, workItemId, fieldId, optionId, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel()),
            { HasError: true, Error: WorkItemNotFoundError } => NotFound(ErrorResponses.WorkItemNotFoundError),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: FieldNotInWorkItemTypeError e } => BadRequest(ErrorResponses.FieldNotInWorkItemTypeError(e.FieldId)),
            { HasError: true, Error: FieldValueTypeMismatchError e } => BadRequest(ErrorResponses.FieldValueTypeMismatchError(e.FieldId)),
            { HasError: true, Error: OptionNotValidForFieldError e } => BadRequest(ErrorResponses.OptionNotValidForFieldError(e.FieldId, e.OptionId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deselects an option on a MultiOption field. Idempotent: removing an option that isn't selected (or from an item
    /// that doesn't exist) still succeeds, and so does removing one from an item in a project the signed-in user can't
    /// see, which is left as it is.
    /// </summary>
    /// <param name="workItemId">The item's id.</param>
    /// <param name="fieldId">The field's id.</param>
    /// <param name="optionId">The option to deselect.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The option is deselected (or already was, or the item isn't visible to the signed-in user).</response>
    /// <response code="400">The field is required and this is its last selected option.</response>
    /// <response code="403">The signed-in user can see the item's project but isn't a Contributor there.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{fieldId:guid}/options/{optionId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> RemoveMultiOptionValue(Guid workItemId, Guid fieldId, Guid optionId, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await fieldsService.RemoveMultiOptionValue(caller.Data, workItemId, fieldId, optionId, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            { HasError: true, Error: RequiredFieldCannotBeClearedError e } => BadRequest(ErrorResponses.RequiredFieldCannotBeClearedError(e.FieldId)),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
