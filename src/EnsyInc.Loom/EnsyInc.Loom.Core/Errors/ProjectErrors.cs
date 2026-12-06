using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record ProjectNotFoundError() : Error(ErrorCodes.ProjectNotFoundError, "The project was not found.");

/// <param name="ExistingProjectId">The clashing project, or null when the caller can't see it.</param>
public sealed record ProjectKeyAlreadyExistsError(Guid? ExistingProjectId) : Error(ErrorCodes.ProjectKeyAlreadyExistsError, "A project with this key already exists.");
