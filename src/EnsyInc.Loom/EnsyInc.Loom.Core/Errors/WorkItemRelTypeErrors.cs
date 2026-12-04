using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record WorkItemRelTypeNotFoundError() : Error(ErrorCodes.WorkItemRelTypeNotFoundError, "The relationship type was not found.");

public sealed record WorkItemRelTypeNameAlreadyExistsError(Guid ExistingRelTypeId) : Error(ErrorCodes.WorkItemRelTypeNameAlreadyExistsError, "A relationship type with this name already exists.");

public sealed record WorkItemRelTypeInUseError() : Error(ErrorCodes.WorkItemRelTypeInUseError, "The relationship type is used by at least one link and cannot be deleted.");

public sealed record WorkItemRelTypeSymmetryLockedError() : Error(ErrorCodes.WorkItemRelTypeSymmetryLockedError, "The relationship type is used by at least one link, so it can't switch between symmetric and directional.");
