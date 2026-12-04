using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IProjectsService
{
    public Task<Result<IEnumerable<Project>>> ListProjects(CancellationToken ct);
    public Task<Result<Project>> GetProject(Guid id, CancellationToken ct);

    /// <summary>Creates a project, making <paramref name="caller"/> its Admin member in the same transaction.</summary>
    public Task<Result<Project>> CreateProject(Caller caller, Project project, CancellationToken ct);

    public Task<Result<Project>> UpdateProject(Guid id, string name, CancellationToken ct);

    public Task<Result> SoftDeleteProject(Guid id, CancellationToken ct);
}
