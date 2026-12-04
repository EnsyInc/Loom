using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record FieldNotInWorkItemTypeError(Guid FieldId) : Error(ErrorCodes.FieldNotInWorkItemTypeError, "The field does not belong to the work item's type.");

public sealed record FieldValueTypeMismatchError(Guid FieldId) : Error(ErrorCodes.FieldValueTypeMismatchError, "The value does not match the field's data type.");

public sealed record OptionNotValidForFieldError(Guid FieldId, Guid OptionId) : Error(ErrorCodes.OptionNotValidForFieldError, "The option does not belong to the field.");

public sealed record RequiredFieldMissingValueError(Guid FieldId) : Error(ErrorCodes.RequiredFieldMissingValueError, "A required field has no value.");

public sealed record RequiredFieldCannotBeClearedError(Guid FieldId) : Error(ErrorCodes.RequiredFieldCannotBeClearedError, "A required field's value cannot be cleared.");

public sealed record DuplicateFieldValueError(Guid FieldId) : Error(ErrorCodes.DuplicateFieldValueError, "A value was supplied more than once for the same field.");
