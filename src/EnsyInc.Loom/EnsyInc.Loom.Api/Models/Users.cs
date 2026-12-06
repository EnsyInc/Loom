using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>The signed-in user's profile.</summary>
/// <param name="Id">The user's unique identifier.</param>
/// <param name="FirstName">The user's first name.</param>
/// <param name="LastName">The user's last name.</param>
/// <param name="Email">The user's email address.</param>
/// <param name="CreatedAt">When the user first signed in, in UTC.</param>
/// <param name="UpdatedAt">When the user's profile was last refreshed, in UTC. Populated when the user is created.</param>
/// <param name="IsAdmin">Whether the signed-in user is a site admin (has the <c>Loom.Admin</c> app role).</param>
[PublicAPI]
public sealed record GetUserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    bool IsAdmin);

/// <summary>A user, as listed when searching for users (e.g. to find someone to add to a project).</summary>
/// <param name="Id">The user's unique identifier.</param>
/// <param name="FirstName">The user's first name.</param>
/// <param name="LastName">The user's last name.</param>
/// <param name="Email">The user's email address.</param>
[PublicAPI]
public sealed record UserSummaryResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email);

/// <summary>Users matching a search.</summary>
/// <param name="Users">The matching users, ordered by name.</param>
[PublicAPI]
public sealed record GetUsersResponse(IEnumerable<UserSummaryResponse> Users);
