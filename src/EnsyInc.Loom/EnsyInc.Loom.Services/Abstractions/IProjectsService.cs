using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IProjectsService
{
    /// <summary>Lists the projects <paramref name="caller"/> can see: all of them for a site admin, otherwise the ones they are a member of.</summary>
    public Task<Result<IEnumerable<Project>>> ListProjects(Caller caller, CancellationToken ct);

    /// <summary>Gets a project. Fails with <see cref="Core.Errors.ProjectNotFoundError"/> when it doesn't exist or <paramref name="caller"/> can't see it.</summary>
    public Task<Result<Project>> GetProject(Caller caller, Guid id, CancellationToken ct);

    /// <summary>
    /// Gets the keys of the given (live) projects, by id. Not access-checked: it is for labeling work items the
    /// caller was already allowed to read (e.g. "KEY-12"), whose projects may not all be in their project list.
    /// </summary>
    public Task<Result<IReadOnlyDictionary<Guid, string>>> GetProjectKeys(IEnumerable<Guid> projectIds, CancellationToken ct);

    /// <summary>Creates a project, making <paramref name="caller"/> its Admin member in the same transaction.</summary>
    public Task<Result<Project>> CreateProject(Caller caller, Project project, CancellationToken ct);

    /// <summary>Renames a project. Needs the project's Admin role.</summary>
    public Task<Result<Project>> UpdateProject(Caller caller, Guid id, string name, CancellationToken ct);

    /// <summary>Deletes a project. Needs the project's Admin role. Idempotent: a project that doesn't exist, or that the caller can't see, is (to them) already deleted.</summary>
    public Task<Result> SoftDeleteProject(Caller caller, Guid id, CancellationToken ct);
}
