using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.EntityFramework;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class UserRepo : BaseRepository<UserEntity>, IUserRepo
{
    private readonly LoomDbContext _dbContext;
    private readonly ILogger<UserRepo> _logger;

    public UserRepo(LoomDbContext dbContext, ILogger<UserRepo> logger) : base(dbContext, dbContext.Users, logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<UserEntity>>> Search(string? search, int limit, CancellationToken ct)
    {
        try
        {
            var users = _dbContext.Users.Where(u => u.DeletedAt == null);

            if (search is not null)
            {
                users = users.Where(u => u.FirstName.Contains(search) || u.LastName.Contains(search) || u.Email.Contains(search));
            }

            var page = await users
                .OrderBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .ThenBy(u => u.Email)
                .ThenBy(u => u.Id)
                .Take(limit)
                .ToListAsync(ct);

            return Result.Ok<IReadOnlyList<UserEntity>>(page);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to search users.");
            return Result.FromError<IReadOnlyList<UserEntity>>(new UnexpectedError());
        }
    }
}
