using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record SprintNotFoundError() : Error(ErrorCodes.SprintNotFoundError, "The sprint was not found.");

public sealed record SprintNameAlreadyExistsError(Guid ExistingSprintId) : Error(ErrorCodes.SprintNameAlreadyExistsError, "A sprint with this name already exists in the project.");

public sealed record SprintClosedError() : Error(ErrorCodes.SprintClosedError, "The sprint is closed and can no longer be changed.");

public sealed record SprintHasItemsError() : Error(ErrorCodes.SprintHasItemsError, "The sprint still has work items in it and cannot be deleted.");

public sealed record SprintNotPlannedError() : Error(ErrorCodes.SprintNotPlannedError, "Only a planned sprint can be started.");

public sealed record ActiveSprintExistsError(Guid ActiveSprintId) : Error(ErrorCodes.ActiveSprintExistsError, "The project already has an active sprint.");

public sealed record SprintNotActiveError() : Error(ErrorCodes.SprintNotActiveError, "Only an active sprint can be closed.");

public sealed record SprintNotInProjectError() : Error(ErrorCodes.SprintNotInProjectError, "The sprint belongs to a different project than the work item.");
