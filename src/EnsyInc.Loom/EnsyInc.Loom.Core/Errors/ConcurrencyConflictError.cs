using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

/// <summary>The change kept colliding with concurrent changes (the database aborted every attempt); retrying later may succeed.</summary>
public sealed record ConcurrencyConflictError() : Error(ErrorCodes.ConcurrencyConflictError, "The change conflicted with a concurrent change.");
