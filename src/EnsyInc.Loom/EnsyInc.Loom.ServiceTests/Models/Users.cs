namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record GetUserResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    bool IsAdmin);

public sealed record UserSummaryResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email);

public sealed record GetUsersResponse(IEnumerable<UserSummaryResponse> Users);
