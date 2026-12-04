using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record WorkItemNotFoundError() : Error(ErrorCodes.WorkItemNotFoundError, "The work item was not found.");

public sealed record TypeNotOptedIntoProjectError() : Error(ErrorCodes.TypeNotOptedIntoProjectError, "The project has not opted into this work item type.");

public sealed record TypeInUseInProjectError() : Error(ErrorCodes.TypeInUseInProjectError, "The project still has work items of this type, so it cannot opt out of it.");

public sealed record TypeHasNoInitialStatusError() : Error(ErrorCodes.TypeHasNoInitialStatusError, "The work item type has no initial status configured yet.");

public sealed record InvalidStatusTransitionError() : Error(ErrorCodes.InvalidStatusTransitionError, "There is no transition from the work item's current status to the requested status.");

public sealed record WorkItemCannotBeItsOwnParentError() : Error(ErrorCodes.WorkItemCannotBeItsOwnParentError, "A work item cannot be its own parent.");

public sealed record ParentMustBeInSameProjectError() : Error(ErrorCodes.ParentMustBeInSameProjectError, "A work item's parent must be in the same project.");

public sealed record ParentCycleDetectedError() : Error(ErrorCodes.ParentCycleDetectedError, "Setting this parent would create a cycle in the work item's ancestor chain.");
