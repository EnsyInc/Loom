using EnsyInc.Loom.Core.Models;

using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Services.Abstractions;

public interface IWorkItemRelTypesService
{
    public Task<Result<IEnumerable<WorkItemRelType>>> ListRelTypes(CancellationToken ct);

    public Task<Result<WorkItemRelType>> GetRelType(Guid id, CancellationToken ct);

    public Task<Result<WorkItemRelType>> CreateRelType(WorkItemRelType relType, CancellationToken ct);

    public Task<Result<WorkItemRelType>> UpdateRelType(WorkItemRelType relType, CancellationToken ct);

    public Task<Result> SoftDeleteRelType(Guid id, CancellationToken ct);
}
