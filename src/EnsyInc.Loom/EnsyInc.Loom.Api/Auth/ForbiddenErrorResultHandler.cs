using EnsyInc.Loom.Api.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace EnsyInc.Loom.Api.Auth;

/// <summary>
/// Writes the same <see cref="ErrorResponses.ForbiddenError"/> body a controller returns for a <c>ForbiddenError</c> when an
/// authorization policy (e.g. <see cref="LoomPolicies.SiteAdmin"/>) rejects a signed-in caller, instead of an empty 403.
/// Every other outcome is left to the default handler.
/// </summary>
internal sealed class ForbiddenErrorResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(ErrorResponses.ForbiddenError, context.RequestAborted);
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
