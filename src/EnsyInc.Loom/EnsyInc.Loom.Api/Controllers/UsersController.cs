using EnsyInc.Loom.Api.Auth;
using EnsyInc.Loom.Api.Exceptions;
using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Api.Models.Mappers;
using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Services.Abstractions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnsyInc.Loom.Api.Controllers;

/// <summary>Users: the signed-in user's own profile, finding users, and (site admins only) deleting them.</summary>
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
    /// Lists users whose first name, last name or email contains <paramref name="search"/> (case-insensitive),
    /// ordered by name, at most 50. Without a search term, lists the first 50 users. Open to every signed-in user,
    /// e.g. to find someone to add to a project.
    /// </summary>
    /// <param name="search">Text to look for in users' names and emails.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="200">The matching users.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType(typeof(GetUsersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetUsers([FromQuery] string? search, CancellationToken ct)
    {
        var result = await usersService.SearchUsers(search, ct);

        return result switch
        {
            { HasError: false } => Ok(new GetUsersResponse(result.Data.Select(u => u.ToSummaryModel()))),
            _ => throw new UnhandledResultErrorException(),
        };
    }

    /// <summary>
    /// Deletes the signed-in user's own account, along with the saved queries they own. Work items, history
    /// and field values that reference the user are kept as they are. Signing in again afterwards (even with
    /// the same, still-valid token) provisions a brand-new user with a new id.
    /// </summary>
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

    /// <summary>
    /// Deletes another user's account, the same way as <c>DELETE /users/me</c>: their saved queries go with them,
    /// while work items, history and field values that reference them are kept. Site admins only. Idempotent:
    /// deleting a user that doesn't exist (or was already deleted) still succeeds.
    /// </summary>
    /// <param name="id">The user's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <response code="204">The user is deleted (or was already gone).</response>
    /// <response code="403">The signed-in user is not a site admin.</response>
    /// <response code="404">The signed-in user has no matching profile.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteUser(Guid id, CancellationToken ct)
    {
        var caller = await currentUserResolver.GetCaller(ct);
        if (caller.HasError)
        {
            return NotFound(ErrorResponses.UserNotFoundError);
        }

        var result = await usersService.DeleteUser(caller.Data, id, ct);

        return result switch
        {
            { HasError: false } => NoContent(),
            { HasError: true, Error: ForbiddenError } => StatusCode(StatusCodes.Status403Forbidden, ErrorResponses.ForbiddenError),
            _ => throw new UnhandledResultErrorException(),
        };
    }
}
