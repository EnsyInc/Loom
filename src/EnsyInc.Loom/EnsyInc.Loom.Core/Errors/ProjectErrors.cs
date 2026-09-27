using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

public sealed record ProjectNotFoundError() : Error(ErrorCodes.ProjectNotFoundError, "The project was not found.");

public sealed record ProjectKeyAlreadyExistsError(Guid ExistingProjectId) : Error(ErrorCodes.ProjectKeyAlreadyExistsError, "A project with this key already exists.");
