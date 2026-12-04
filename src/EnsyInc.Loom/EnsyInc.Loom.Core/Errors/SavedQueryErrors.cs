using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

/// <summary>
/// The saved query doesn't exist, or it is another user's private query (which is reported the same way, so
/// its existence isn't leaked).
/// </summary>
public sealed record SavedQueryNotFoundError() : Error(ErrorCodes.SavedQueryNotFoundError, "The saved query was not found.");

public sealed record SavedQueryNameAlreadyExistsError(Guid ExistingSavedQueryId) : Error(ErrorCodes.SavedQueryNameAlreadyExistsError, "You already have a saved query with this name.");

/// <summary>The saved query is shared, so the caller can see it, but only its owner can change or delete it.</summary>
public sealed record SavedQueryNotOwnerError() : Error(ErrorCodes.SavedQueryNotOwnerError, "Only the saved query's owner can change or delete it.");
