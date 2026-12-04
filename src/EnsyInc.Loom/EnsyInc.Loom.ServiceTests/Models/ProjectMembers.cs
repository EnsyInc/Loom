namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record SetProjectMemberRequest(ProjectRole Role);

public sealed record GetProjectMemberResponse(
    Guid UserId,
    string FirstName,
    string LastName,
    string Email,
    ProjectRole Role);

public sealed record GetProjectMembersResponse(IEnumerable<GetProjectMemberResponse> Members);
