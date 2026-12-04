using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Api.Auth;

internal sealed class CurrentUserResolver(
    IHttpContextAccessor httpContextAccessor,
    IUsersService usersService) : ICurrentUserResolver
{
    public async Task<Result<Guid>> GetCurrentUserId(CancellationToken ct)
    {
        // Guaranteed present: every caller is an [Authorize] action, and JwtBearerEvents.OnTokenValidated
        // already fails any token missing this claim, so no request reaches here without it.
        var entraObjectId = httpContextAccessor.HttpContext!.User.FindFirst("oid")!.Value;
        var result = await usersService.GetByEntraObjectId(entraObjectId, ct);

        return result.HasError ? Result.FromError<Guid>(result.Error) : Result.Ok(result.Data.Id);
    }

    public async Task<Result<Caller>> GetCaller(CancellationToken ct)
    {
        var userId = await GetCurrentUserId(ct);

        return userId.HasError ? Result.FromError<Caller>(userId.Error) : Result.Ok(new Caller(userId.Data, IsSiteAdmin()));
    }

    public bool IsSiteAdmin()
        => httpContextAccessor.HttpContext!.User.HasClaim(LoomRoles.ClaimType, LoomRoles.SiteAdmin);
}
