using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record LinkTargetNotFoundError() : Error(ErrorCodes.LinkTargetNotFoundError, "The work item to link to was not found.");

public sealed record WorkItemCannotLinkToItselfError() : Error(ErrorCodes.WorkItemCannotLinkToItselfError, "A work item cannot be linked to itself.");

public sealed record WorkItemLinkAlreadyExistsError(Guid ExistingLinkId) : Error(ErrorCodes.WorkItemLinkAlreadyExistsError, "These work items are already linked with this relationship type.");
