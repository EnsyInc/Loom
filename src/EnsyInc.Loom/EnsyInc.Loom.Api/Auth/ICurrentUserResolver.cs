using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Api.Auth;

/// <summary>Resolves the signed-in caller to their <c>User</c> row.</summary>
public interface ICurrentUserResolver
{
    /// <summary>
    /// Gets the signed-in user's id. Fails with <see cref="Core.Errors.UserNotFoundError"/> if
    /// they have no profile.
    /// </summary>
    public Task<Result<Guid>> GetCurrentUserId(CancellationToken ct);
}
