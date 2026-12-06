namespace EnsyInc.Loom.Api.Models;

internal static class ErrorResponses
{
    public static readonly ErrorResponse ForbiddenError = new("Forbidden", "You are not allowed to perform this action.", []);

    public static readonly ErrorResponse ConcurrencyConflictError = new("ConcurrencyConflict", "The change conflicted with a concurrent change. Try again.", []);

    public static readonly ErrorResponse ProjectNotFoundError = new("ProjectNotFound", "The requested project was not found.", []);

    public static readonly ErrorResponse LastProjectAdminError = new("LastProjectAdmin", "The project's last Admin cannot be removed or demoted.", []);

    public static readonly ErrorResponse TplWorkItemStatusNotFoundError = new("TplWorkItemStatusNotFound", "The requested status was not found.", []);

    public static readonly ErrorResponse TplWorkItemStatusInUseError = new("TplWorkItemStatusInUse", "The status is used by at least one work item type and cannot be deleted.", []);

    public static readonly ErrorResponse TplWorkItemNotFoundError = new("TplWorkItemNotFound", "The requested work item type was not found.", []);

    public static readonly ErrorResponse TplWorkItemInUseError = new("TplWorkItemInUse", "The work item type is used by at least one project and cannot be deleted.", []);

    public static readonly ErrorResponse StatusNotInTypeWorkflowError = new("StatusNotInTypeWorkflow", "The status is not one of the work item type's statuses.", []);

    public static readonly ErrorResponse InitialStatusCannotBeRemovedError = new("InitialStatusCannotBeRemoved", "The status is the work item type's initial status and cannot be removed from it.", []);

    public static readonly ErrorResponse StatusHasTransitionsError = new("StatusHasTransitions", "The status still has transitions to or from it for this work item type.", []);

    public static readonly ErrorResponse SameStatusTransitionError = new("SameStatusTransition", "A transition's from and to status must be different.", []);

    public static readonly ErrorResponse TplWorkItemFieldNotFoundError = new("TplWorkItemFieldNotFound", "The requested field was not found.", []);

    public static readonly ErrorResponse TplWorkItemFieldInUseError = new("TplWorkItemFieldInUse", "The field still has options and cannot be deleted.", []);

    public static readonly ErrorResponse TplWorkItemFieldOptionNotFoundError = new("TplWorkItemFieldOptionNotFound", "The requested field option was not found.", []);

    public static readonly ErrorResponse FieldDoesNotSupportOptionsError = new("FieldDoesNotSupportOptions", "Only Option and MultiOption fields can have options.", []);

    public static readonly ErrorResponse UserNotFoundError = new("UserNotFound", "The signed-in user has no matching profile.", []);

    public static readonly ErrorResponse ReferencedUserNotFoundError = new("ReferencedUserNotFound", "The referenced user was not found.", []);

    public static readonly ErrorResponse WorkItemNotFoundError = new("WorkItemNotFound", "The requested work item was not found.", []);

    public static readonly ErrorResponse TypeNotOptedIntoProjectError = new("TypeNotOptedIntoProject", "The project has not opted into this work item type.", []);

    public static readonly ErrorResponse TypeInUseInProjectError = new("TypeInUseInProject", "The project still has work items of this type, so it cannot opt out of it.", []);

    public static readonly ErrorResponse TypeHasNoInitialStatusError = new("TypeHasNoInitialStatus", "The work item type has no initial status configured yet.", []);

    public static readonly ErrorResponse InvalidStatusTransitionError = new("InvalidStatusTransition", "There is no transition from the work item's current status to the requested status.", []);

    public static readonly ErrorResponse WorkItemCannotBeItsOwnParentError = new("WorkItemCannotBeItsOwnParent", "A work item cannot be its own parent.", []);

    public static readonly ErrorResponse ParentMustBeInSameProjectError = new("ParentMustBeInSameProject", "A work item's parent must be in the same project.", []);

    public static readonly ErrorResponse ParentCycleDetectedError = new("ParentCycleDetected", "Setting this parent would create a cycle in the work item's ancestor chain.", []);

    public static readonly ErrorResponse WorkItemRelTypeNotFoundError = new("WorkItemRelTypeNotFound", "The requested relationship type was not found.", []);

    public static readonly ErrorResponse WorkItemRelTypeInUseError = new("WorkItemRelTypeInUse", "The relationship type is used by at least one link and cannot be deleted.", []);

    public static readonly ErrorResponse WorkItemRelTypeSymmetryLockedError = new("WorkItemRelTypeSymmetryLocked", "The relationship type is used by at least one link, so it can't switch between symmetric and directional.", []);

    public static readonly ErrorResponse LinkTargetNotFoundError = new("LinkTargetNotFound", "The work item to link to was not found.", []);

    public static readonly ErrorResponse WorkItemCannotLinkToItselfError = new("WorkItemCannotLinkToItself", "A work item cannot be linked to itself.", []);

    public static readonly ErrorResponse SprintNotFoundError = new("SprintNotFound", "The requested sprint was not found.", []);

    public static readonly ErrorResponse SprintClosedError = new("SprintClosed", "The sprint is closed and can no longer be changed.", []);

    public static readonly ErrorResponse SprintHasItemsError = new("SprintHasItems", "The sprint still has work items in it and cannot be deleted.", []);

    public static readonly ErrorResponse SprintNotPlannedError = new("SprintNotPlanned", "Only a planned sprint can be started.", []);

    public static readonly ErrorResponse SprintNotActiveError = new("SprintNotActive", "Only an active sprint can be closed.", []);

    public static readonly ErrorResponse SprintNotInProjectError = new("SprintNotInProject", "The sprint belongs to a different project than the work item.", []);

    public static readonly ErrorResponse SavedQueryNotFoundError = new("SavedQueryNotFound", "The requested saved query was not found.", []);

    public static readonly ErrorResponse SavedQueryNotOwnerError = new("SavedQueryNotOwner", "Only the saved query's owner can change or delete it.", []);

    public static readonly ErrorResponse UnexpectedError =new("UnexpectedError", "An unexpected error occurred.", []);

    public static ErrorResponse ValidationError(Dictionary<string, string> parameters)
        => new("ValidationError", "One or more fields failed validation.", parameters);

    public static ErrorResponse TplWorkItemStatusNameAlreadyExistsError(Guid existingStatusId)
        => new("TplWorkItemStatusNameAlreadyExists", "A status with this name already exists.", new Dictionary<string, string> { ["ExistingStatusId"] = existingStatusId.ToString() });

    public static ErrorResponse TplWorkItemNameAlreadyExistsError(Guid existingTypeId)
        => new("TplWorkItemNameAlreadyExists", "A work item type with this name already exists.", new Dictionary<string, string> { ["ExistingTypeId"] = existingTypeId.ToString() });

    public static ErrorResponse StatusTransitionAlreadyExistsError(Guid existingTransitionId)
        => new("StatusTransitionAlreadyExists", "This transition already exists for the work item type.", new Dictionary<string, string> { ["ExistingTransitionId"] = existingTransitionId.ToString() });

    public static ErrorResponse TplWorkItemFieldKeyAlreadyExistsError(Guid existingFieldId)
        => new("TplWorkItemFieldKeyAlreadyExists", "A field with this key already exists on the work item type.", new Dictionary<string, string> { ["ExistingFieldId"] = existingFieldId.ToString() });

    public static ErrorResponse TplWorkItemFieldOptionValueAlreadyExistsError(Guid existingOptionId)
        => new("TplWorkItemFieldOptionValueAlreadyExists", "An option with this value already exists on the field.", new Dictionary<string, string> { ["ExistingOptionId"] = existingOptionId.ToString() });

    /// <summary>Names the existing project only when <paramref name="existingProjectId"/> is given (the caller can see it).</summary>
    public static ErrorResponse ProjectKeyAlreadyExistsError(Guid? existingProjectId)
        => new("ProjectKeyAlreadyExists", "A project with this key already exists.", existingProjectId is { } id ? new Dictionary<string, string> { ["ExistingProjectId"] = id.ToString() } : []);

    public static ErrorResponse FieldNotInWorkItemTypeError(Guid fieldId)
        => new("FieldNotInWorkItemType", "The field does not belong to the work item's type.", new Dictionary<string, string> { ["FieldId"] = fieldId.ToString() });

    public static ErrorResponse FieldValueTypeMismatchError(Guid fieldId)
        => new("FieldValueTypeMismatch", "The value does not match the field's data type.", new Dictionary<string, string> { ["FieldId"] = fieldId.ToString() });

    public static ErrorResponse OptionNotValidForFieldError(Guid fieldId, Guid optionId)
        => new("OptionNotValidForField", "The option does not belong to the field.", new Dictionary<string, string> { ["FieldId"] = fieldId.ToString(), ["OptionId"] = optionId.ToString() });

    public static ErrorResponse RequiredFieldMissingValueError(Guid fieldId)
        => new("RequiredFieldMissingValue", "A required field has no value.", new Dictionary<string, string> { ["FieldId"] = fieldId.ToString() });

    public static ErrorResponse RequiredFieldCannotBeClearedError(Guid fieldId)
        => new("RequiredFieldCannotBeCleared", "A required field's value cannot be cleared.", new Dictionary<string, string> { ["FieldId"] = fieldId.ToString() });

    public static ErrorResponse WorkItemRelTypeNameAlreadyExistsError(Guid existingRelTypeId)
        => new("WorkItemRelTypeNameAlreadyExists", "A relationship type with this name already exists.", new Dictionary<string, string> { ["ExistingRelationshipTypeId"] = existingRelTypeId.ToString() });

    public static ErrorResponse WorkItemLinkAlreadyExistsError(Guid existingLinkId)
        => new("WorkItemLinkAlreadyExists", "These work items are already linked with this relationship type.", new Dictionary<string, string> { ["ExistingLinkId"] = existingLinkId.ToString() });

    public static ErrorResponse SprintNameAlreadyExistsError(Guid existingSprintId)
        => new("SprintNameAlreadyExists", "A sprint with this name already exists in the project.", new Dictionary<string, string> { ["ExistingSprintId"] = existingSprintId.ToString() });

    public static ErrorResponse ActiveSprintExistsError(Guid activeSprintId)
        => new("ActiveSprintExists", "The project already has an active sprint.", new Dictionary<string, string> { ["ActiveSprintId"] = activeSprintId.ToString() });

    public static ErrorResponse DuplicateFieldValueError(Guid fieldId)
        => new("DuplicateFieldValue", "A value was supplied more than once for the same field.", new Dictionary<string, string> { ["FieldId"] = fieldId.ToString() });

    public static ErrorResponse SavedQueryNameAlreadyExistsError(Guid existingSavedQueryId)
        => new("SavedQueryNameAlreadyExists", "You already have a saved query with this name.", new Dictionary<string, string> { ["ExistingSavedQueryId"] = existingSavedQueryId.ToString() });
}
