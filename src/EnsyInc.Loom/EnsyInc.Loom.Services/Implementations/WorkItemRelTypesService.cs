using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class WorkItemRelTypesService(IWorkItemRelTypeRepo relTypeRepo, IWorkItemRelRepo relRepo) : IWorkItemRelTypesService
{
    public async Task<Result<IEnumerable<WorkItemRelType>>> ListRelTypes(CancellationToken ct)
    {
        var result = await relTypeRepo.GetAll(ct);
        return result.HasError
            ? Result.FromError<IEnumerable<WorkItemRelType>>(new UnexpectedError())
            : Result.Ok(result.Data.Select(e => e.ToCoreModel()));
    }

    public async Task<Result<WorkItemRelType>> GetRelType(Guid id, CancellationToken ct)
    {
        var result = await relTypeRepo.GetById(id, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<WorkItemRelTypeEntity> => Result.FromError<WorkItemRelType>(new WorkItemRelTypeNotFoundError()),
                _ => Result.FromError<WorkItemRelType>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<WorkItemRelType>> CreateRelType(Caller caller, WorkItemRelType relType, CancellationToken ct)
    {
        if (!caller.IsSiteAdmin)
        {
            return Result.FromError<WorkItemRelType>(new ForbiddenError());
        }

        var result = await relTypeRepo.Insert(relType.ToEntityModel(), ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                UniqueConstraintViolationError => await BuildNameAlreadyExistsError(relType.Name, ct),
                _ => Result.FromError<WorkItemRelType>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<WorkItemRelType>> UpdateRelType(Caller caller, WorkItemRelType relType, CancellationToken ct)
    {
        if (!caller.IsSiteAdmin)
        {
            return Result.FromError<WorkItemRelType>(new ForbiddenError());
        }

        var existing = await GetRelType(relType.Id, ct);
        if (existing.HasError)
        {
            return Result.FromError<WorkItemRelType>(existing.Error);
        }

        // Symmetric links are stored as one canonical row and directional ones are not, so existing
        // links would be wrong under the other mode. Renaming is fine; flipping symmetry needs no links.
        if (existing.Data.IsSymmetric != relType.IsSymmetric)
        {
            var inUse = await IsInUse(relType.Id, ct);
            if (inUse.HasError)
            {
                return Result.FromError<WorkItemRelType>(inUse.Error);
            }

            if (inUse.Data)
            {
                return Result.FromError<WorkItemRelType>(new WorkItemRelTypeSymmetryLockedError());
            }
        }

        var updateResult = await relTypeRepo.Update(relType.Id, updates =>
        {
            updates.AddUpdate(t => t.Name, _ => relType.Name);
            updates.AddUpdate(t => t.InverseName, _ => relType.InverseName);
        }, ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<WorkItemRelType>(new WorkItemRelTypeNotFoundError()),
                UniqueConstraintViolationError => await BuildNameAlreadyExistsError(relType.Name, ct),
                _ => Result.FromError<WorkItemRelType>(new UnexpectedError()),
            };
        }

        return Result.Ok(existing.Data with { Name = relType.Name, InverseName = relType.InverseName, UpdatedAt = DateTime.UtcNow });
    }

    public async Task<Result> SoftDeleteRelType(Caller caller, Guid id, CancellationToken ct)
    {
        if (!caller.IsSiteAdmin)
        {
            return Result.FromError(new ForbiddenError());
        }

        var inUse = await IsInUse(id, ct);
        if (inUse.HasError)
        {
            return Result.FromError(inUse.Error);
        }

        if (inUse.Data)
        {
            return Result.FromError(new WorkItemRelTypeInUseError());
        }

        var result = await relTypeRepo.SoftDelete(id, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                DeleteOperationFailedError => Result.Ok(),
                _ => Result.FromError(new UnexpectedError()),
            };
        }

        return Result.Ok();
    }

    private async Task<Result<bool>> IsInUse(Guid id, CancellationToken ct)
    {
        var links = await relRepo.GetManyByExpression(r => r.TypeId == id, ct);
        return links.HasError
            ? Result.FromError<bool>(new UnexpectedError())
            : Result.Ok(links.Data.Any());
    }

    private async Task<Result<WorkItemRelType>> BuildNameAlreadyExistsError(string name, CancellationToken ct)
    {
        var existing = await relTypeRepo.GetByExpression(t => t.Name == name, ct);

        return existing.HasError
            ? Result.FromError<WorkItemRelType>(new UnexpectedError())
            : Result.FromError<WorkItemRelType>(new WorkItemRelTypeNameAlreadyExistsError(existing.Data.Id));
    }
}
