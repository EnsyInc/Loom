using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Interfaces;

namespace EnsyInc.Loom.DataAccess.Abstractions;

public interface IUserRepo : IRepository<UserEntity>
{
    /// <summary>
    /// Lists live users whose first name, last name or email contains <paramref name="search"/> (all live users
    /// when it is null), ordered by first name, then last name, then email, returning at most
    /// <paramref name="limit"/> of them.
    /// </summary>
    Task<Result<IReadOnlyList<UserEntity>>> Search(string? search, int limit, CancellationToken ct);
}
