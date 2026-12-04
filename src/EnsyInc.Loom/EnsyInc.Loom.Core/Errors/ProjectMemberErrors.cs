using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

/// <summary>The change would leave the project without an Admin member.</summary>
public sealed record LastProjectAdminError() : Error(ErrorCodes.LastProjectAdminError, "The project's last Admin cannot be removed or demoted.");
