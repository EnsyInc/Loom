using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Api.Auth;

/// <summary>Resolves the signed-in caller to their <c>User</c> row and site-wide role.</summary>
public interface ICurrentUserResolver
{
    /// <summary>
    /// Gets the signed-in user's id. Fails with <see cref="Core.Errors.UserNotFoundError"/> if
    /// they have no profile.
    /// </summary>
    public Task<Result<Guid>> GetCurrentUserId(CancellationToken ct);

    /// <summary>
    /// Gets the signed-in caller: their user id and whether they are a site admin. Fails with
    /// <see cref="Core.Errors.UserNotFoundError"/> if they have no profile.
    /// </summary>
    public Task<Result<Caller>> GetCaller(CancellationToken ct);

    /// <summary>Whether the signed-in caller's token carries the site admin app role (<see cref="LoomRoles.SiteAdmin"/>).</summary>
    public bool IsSiteAdmin();
}
