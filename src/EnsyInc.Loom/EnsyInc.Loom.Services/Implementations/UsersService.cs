using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

namespace EnsyInc.Loom.Services.Implementations;

internal sealed class UsersService(IUserRepo userRepo, ISavedQueryRepo savedQueryRepo, IProjectMemberRepo memberRepo, IUnitOfWork unitOfWork) : IUsersService
{
    public async Task<Result<User>> GetByEntraObjectId(string entraObjectId, CancellationToken ct)
    {
        var result = await userRepo.GetByExpression(u => u.EntraObjectId == entraObjectId, ct);

        if (result.HasError)
        {
            return result.Error switch
            {
                EntityNotFoundError<UserEntity> => Result.FromError<User>(new UserNotFoundError()),
                _ => Result.FromError<User>(new UnexpectedError()),
            };
        }

        return Result.Ok(result.Data.ToCoreModel());
    }

    public async Task<Result<User>> UpsertOnLogin(string entraObjectId, string firstName, string lastName, string email, CancellationToken ct)
    {
        var existing = await GetByEntraObjectId(entraObjectId, ct);

        if (existing.HasError)
        {
            return existing.Error is UserNotFoundError
                ? await CreateUser(entraObjectId, firstName, lastName, email, ct)
                : Result.FromError<User>(existing.Error);
        }

        // This runs on every authenticated request, so a normal one only reads: writing the row each time would
        // serialize a user's concurrent requests on its row lock (and bump UpdatedAt on every call).
        var user = existing.Data;
        if (user.FirstName == firstName && user.LastName == lastName && user.Email == email)
        {
            return existing;
        }

        var updateResult = await userRepo.Update(user.Id, updates =>
        {
            updates.AddUpdate(u => u.FirstName, _ => firstName);
            updates.AddUpdate(u => u.LastName, _ => lastName);
            updates.AddUpdate(u => u.Email, _ => email);
        }, ct);

        if (updateResult.HasError)
        {
            return updateResult.Error switch
            {
                UpdateOperationFailedError => Result.FromError<User>(new UserNotFoundError()),
                _ => Result.FromError<User>(new UnexpectedError()),
            };
        }

        return Result.Ok(user with { FirstName = firstName, LastName = lastName, Email = email, UpdatedAt = DateTime.UtcNow });
    }

    private async Task<Result<User>> CreateUser(string entraObjectId, string firstName, string lastName, string email, CancellationToken ct)
    {
        var user = new User { EntraObjectId = entraObjectId, FirstName = firstName, LastName = lastName, Email = email };
        var insertResult = await userRepo.Insert(user.ToEntityModel(), ct);

        if (insertResult.HasError)
        {
            return insertResult.Error switch
            {
                // Two concurrent first-logins for the same entraObjectId: the loser just reads back
                // the winner's row instead of failing, since both requests represent the same user.
                UniqueConstraintViolationError => await GetByEntraObjectId(entraObjectId, ct),
                _ => Result.FromError<User>(new UnexpectedError()),
            };
        }

        return Result.Ok(insertResult.Data.ToCoreModel());
    }

    public async Task<Result<IEnumerable<User>>> SearchUsers(string? search, CancellationToken ct)
    {
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var result = await userRepo.Search(term, IUsersService.MaxSearchResults, ct);

        return result.HasError
            ? Result.FromError<IEnumerable<User>>(new UnexpectedError())
            : Result.Ok(result.Data.Select(u => u.ToCoreModel()));
    }

    public Task<Result> DeleteUser(Caller caller, Guid id, CancellationToken ct)
        => caller.IsSiteAdmin
            ? SoftDeleteUser(id, ct)
            : Task.FromResult(Result.FromError(new ForbiddenError()));

    public Task<Result> SoftDeleteUser(Guid id, CancellationToken ct)
        => unitOfWork.RunInTransaction(async () =>
        {
            var result = await userRepo.SoftDelete(id, ct);

            if (result.HasError)
            {
                return result.Error switch
                {
                    DeleteOperationFailedError => Result.Ok(),
                    _ => Result.FromError(new UnexpectedError()),
                };
            }

            // The user's saved queries (private and shared) go with them. Zero matches is fine.
            var savedQueriesResult = await savedQueryRepo.SoftDelete(q => q.OwnerId == id, ct);
            if (savedQueriesResult.HasError && savedQueriesResult.Error is not BulkDeleteOperationFailedError)
            {
                return Result.FromError(new UnexpectedError());
            }

            // So do their project memberships. Zero matches is fine. This may leave a project without an Admin,
            // which is allowed: site admins can still manage it.
            var membershipsResult = await memberRepo.SoftDelete(m => m.UserId == id, ct);

            return membershipsResult.HasError && membershipsResult.Error is not BulkDeleteOperationFailedError
                ? Result.FromError(new UnexpectedError())
                : Result.Ok();
        }, ct);
}
