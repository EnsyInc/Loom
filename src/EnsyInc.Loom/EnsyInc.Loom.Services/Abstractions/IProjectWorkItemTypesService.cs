using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IProjectWorkItemTypesService
{
    /// <summary>Lists the types a project has opted into. Needs any role in the project (else <see cref="Core.Errors.ProjectNotFoundError"/>).</summary>
    public Task<Result<IEnumerable<TplWorkItem>>> ListTypesForProject(Caller caller, Guid projectId, CancellationToken ct);

    /// <summary>Lists the projects that have opted into a type, among those <paramref name="caller"/> can see.</summary>
    public Task<Result<IEnumerable<Project>>> ListProjectsForType(Caller caller, Guid typeId, CancellationToken ct);

    /// <summary>
    /// Opts a project into a work item type. Needs the project's Admin role. Idempotent — opting into a type
    /// the project already uses is a no-op.
    /// </summary>
    public Task<Result> OptIn(Caller caller, Guid projectId, Guid typeId, CancellationToken ct);

    /// <summary>
    /// Opts a project out of a work item type. Needs the project's Admin role. Idempotent — opting out of a
    /// type the project doesn't use is a no-op.
    /// </summary>
    public Task<Result> OptOut(Caller caller, Guid projectId, Guid typeId, CancellationToken ct);
}
