using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

/// <summary>The caller can see the resource but isn't allowed to perform this action on it.</summary>
public sealed record ForbiddenError() : Error(ErrorCodes.ForbiddenError, "You are not allowed to perform this action.");
