using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Services.Abstractions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>The signed-in user's own profile.</summary>
[ApiController]
[Authorize]
[Route("users")]
[Produces("application/json")]
public sealed class UsersController(IUsersService usersService, ICurrentUserResolver currentUserResolver) : ControllerBase
{
    /// <summary>Gets the signed-in user's profile.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The signed-in user.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("me")]
    [ProducesResponseType(typeof(GetUserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetCurrentUser(CancellationToken ct)
    {
        // Guaranteed present: JwtBearerEvents.OnTokenValidated already fails any token missing this claim,
        // so no request reaches here without it.
        var entraObjectId = User.FindFirst("oid")!.Value;
        var result = await usersService.GetByEntraObjectId(entraObjectId, ct);

        return result switch
        {
            { HasError: false } => Ok(result.Data.ToPublicModel(currentUserResolver.IsSiteAdmin())),
            { HasError: true, Error: UserNotFoundError } => NotFound(ErrorResponses.UserNotFoundError),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deletes the signed-in user's own account, along with the saved queries they own. Work items, history
    /// and field values that reference the user are kept as they are. Signing in again afterwards (even with
    /// the same, still-valid token) provisions a brand-new user with a new id.
    /// </summary>
    /// <remarks>
    /// There is deliberately no <c>DELETE /users/{id}</c>: there is no authorization yet, so deleting other
    /// users waits for the permissions phase.
    /// </remarks>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The signed-in user is deleted.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("me")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteCurrentUser(CancellationToken ct)
    {
        var currentUserId = await currentUserResolver.GetCurrentUserId(ct);
        if (currentUserId.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await usersService.SoftDeleteUser(currentUserId.Data, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
