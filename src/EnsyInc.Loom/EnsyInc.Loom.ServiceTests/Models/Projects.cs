namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record CreateProjectRequest(string Name, string Key);

public sealed record UpdateProjectRequest(string Name);

public sealed record GetProjectResponse(
    Guid Id,
    string Name,
    string Key,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record GetProjectsResponse(IEnumerable<GetProjectResponse> Projects);
