namespace EnsyInc.Loom.Core.Errors;

public static class ErrorCodes
{
    #region Generic Errors

    public const string UnexpectedError = "[UnexpectedError]";
    public const string ForbiddenError = "[ForbiddenError]";
    public const string ConcurrencyConflictError = "[ConcurrencyConflictError]";

    #endregion

    #region Projects

    public const string ProjectNotFoundError = "[ProjectNotFoundError]";
    public const string ProjectKeyAlreadyExistsError = "[ProjectKeyAlreadyExistsError]";

    #endregion

    #region ProjectMembers

    public const string LastProjectAdminError = "[LastProjectAdminError]";

    #endregion

    #region TplWorkItemStatuses

    public const string TplWorkItemStatusNotFoundError = "[TplWorkItemStatusNotFoundError]";
    public const string TplWorkItemStatusNameAlreadyExistsError = "[TplWorkItemStatusNameAlreadyExistsError]";
    public const string TplWorkItemStatusInUseError = "[TplWorkItemStatusInUseError]";

    #endregion

    #region TplWorkItems

    public const string TplWorkItemNotFoundError = "[TplWorkItemNotFoundError]";
    public const string TplWorkItemNameAlreadyExistsError = "[TplWorkItemNameAlreadyExistsError]";
    public const string TplWorkItemInUseError = "[TplWorkItemInUseError]";

    #endregion

    #region WorkItemTypeStatuses

    public const string StatusNotInTypeWorkflowError = "[StatusNotInTypeWorkflowError]";
    public const string InitialStatusCannotBeRemovedError = "[InitialStatusCannotBeRemovedError]";
    public const string StatusHasTransitionsError = "[StatusHasTransitionsError]";

    #endregion

    #region StatusTransitions

    public const string StatusTransitionNotFoundError = "[StatusTransitionNotFoundError]";
    public const string StatusTransitionAlreadyExistsError = "[StatusTransitionAlreadyExistsError]";
    public const string SameStatusTransitionError = "[SameStatusTransitionError]";

    #endregion

    #region TplWorkItemFields

    public const string TplWorkItemFieldNotFoundError = "[TplWorkItemFieldNotFoundError]";
    public const string TplWorkItemFieldKeyAlreadyExistsError = "[TplWorkItemFieldKeyAlreadyExistsError]";
    public const string TplWorkItemFieldInUseError = "[TplWorkItemFieldInUseError]";

    #endregion

    #region TplWorkItemFieldOptions

    public const string TplWorkItemFieldOptionNotFoundError = "[TplWorkItemFieldOptionNotFoundError]";
    public const string TplWorkItemFieldOptionValueAlreadyExistsError = "[TplWorkItemFieldOptionValueAlreadyExistsError]";
    public const string FieldDoesNotSupportOptionsError = "[FieldDoesNotSupportOptionsError]";

    #endregion

    #region Users

    public const string UserNotFoundError = "[UserNotFoundError]";

    #endregion

    #region WorkItems

    public const string WorkItemNotFoundError = "[WorkItemNotFoundError]";
    public const string TypeNotOptedIntoProjectError = "[TypeNotOptedIntoProjectError]";
    public const string TypeInUseInProjectError = "[TypeInUseInProjectError]";
    public const string TypeHasNoInitialStatusError = "[TypeHasNoInitialStatusError]";
    public const string InvalidStatusTransitionError = "[InvalidStatusTransitionError]";
    public const string WorkItemCannotBeItsOwnParentError = "[WorkItemCannotBeItsOwnParentError]";
    public const string ParentMustBeInSameProjectError = "[ParentMustBeInSameProjectError]";
    public const string ParentCycleDetectedError = "[ParentCycleDetectedError]";

    #endregion

    #region WorkItemFields

    public const string FieldNotInWorkItemTypeError = "[FieldNotInWorkItemTypeError]";
    public const string FieldValueTypeMismatchError = "[FieldValueTypeMismatchError]";
    public const string OptionNotValidForFieldError = "[OptionNotValidForFieldError]";
    public const string RequiredFieldMissingValueError = "[RequiredFieldMissingValueError]";
    public const string RequiredFieldCannotBeClearedError = "[RequiredFieldCannotBeClearedError]";
    public const string DuplicateFieldValueError = "[DuplicateFieldValueError]";

    #endregion

    #region WorkItemRelTypes

    public const string WorkItemRelTypeNotFoundError = "[WorkItemRelTypeNotFoundError]";
    public const string WorkItemRelTypeNameAlreadyExistsError = "[WorkItemRelTypeNameAlreadyExistsError]";
    public const string WorkItemRelTypeInUseError = "[WorkItemRelTypeInUseError]";
    public const string WorkItemRelTypeSymmetryLockedError = "[WorkItemRelTypeSymmetryLockedError]";

    #endregion

    #region WorkItemRels

    public const string LinkTargetNotFoundError = "[LinkTargetNotFoundError]";
    public const string WorkItemCannotLinkToItselfError = "[WorkItemCannotLinkToItselfError]";
    public const string WorkItemLinkAlreadyExistsError = "[WorkItemLinkAlreadyExistsError]";

    #endregion

    #region Sprints

    public const string SprintNotFoundError = "[SprintNotFoundError]";
    public const string SprintNameAlreadyExistsError = "[SprintNameAlreadyExistsError]";
    public const string SprintClosedError = "[SprintClosedError]";
    public const string SprintHasItemsError = "[SprintHasItemsError]";
    public const string SprintNotPlannedError = "[SprintNotPlannedError]";
    public const string ActiveSprintExistsError = "[ActiveSprintExistsError]";
    public const string SprintNotActiveError = "[SprintNotActiveError]";
    public const string SprintNotInProjectError = "[SprintNotInProjectError]";

    #endregion

    #region WorkItemQueries

    public const string WorkItemQueryInvalidError = "[WorkItemQueryInvalidError]";

    #endregion

    #region SavedQueries

    public const string SavedQueryNotFoundError = "[SavedQueryNotFoundError]";
    public const string SavedQueryNameAlreadyExistsError = "[SavedQueryNameAlreadyExistsError]";
    public const string SavedQueryNotOwnerError = "[SavedQueryNotOwnerError]";

    #endregion
}
