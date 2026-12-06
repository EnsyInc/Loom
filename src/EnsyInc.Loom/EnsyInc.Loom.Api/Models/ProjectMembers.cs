using System.Text.Json.Serialization;

using EnsyInc.Loom.Core.Models;

using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>The role to give a project member.</summary>
/// <param name="Role">The member's role in the project: <c>Viewer</c>, <c>Contributor</c> or <c>Admin</c>.</param>
[PublicAPI]
public sealed record SetProjectMemberRequest(
    [property: JsonRequired] ProjectRole Role);

/// <summary>A project member.</summary>
/// <param name="UserId">The member's user id.</param>
/// <param name="FirstName">The member's first name.</param>
/// <param name="LastName">The member's last name.</param>
/// <param name="Email">The member's email address.</param>
/// <param name="Role">The member's role in the project.</param>
[PublicAPI]
public sealed record GetProjectMemberResponse(
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    ProjectRole Role);

/// <summary>A project's members.</summary>
/// <param name="Members">The members, ordered by name.</param>
[PublicAPI]
public sealed record GetProjectMembersResponse(IEnumerable<GetProjectMemberResponse> Members);
