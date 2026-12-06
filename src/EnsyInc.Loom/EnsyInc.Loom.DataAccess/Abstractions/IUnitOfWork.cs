using EnsyNet.Core.Results;

namespace EnsyInc.Loom.DataAccess.Abstractions;

/// <summary>
/// Runs a sequence of repo calls in a single database transaction via <see cref="RunInTransaction"/>.
/// All repos share the same <c>LoomDbContext</c> instance within a request scope, so calls made
/// inside that transaction participate in it regardless of which repo they go through.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Runs <paramref name="operation"/> inside a database transaction. Commits if it returns a
    /// result without an error; rolls back (and the error propagates) if it returns an error or throws.
    /// </summary>
    public Task<Result> RunInTransaction(Func<Task<Result>> operation, CancellationToken ct);

    /// <summary>
    /// Like <see cref="RunInTransaction"/>, in a serializable transaction: a check (a read) and the write it guards
    /// can't both pass in two concurrent transactions, because the rows (and ranges) read stay locked until commit.
    /// One of two such transactions deadlocks instead; when the server aborts the transaction like that, the whole
    /// operation is rerun in a new one (a few times at most), whose check then sees the other's write. So
    /// <paramref name="operation"/> must be safe to rerun. If every attempt is aborted, fails with
    /// <see cref="Core.Errors.ConcurrencyConflictError"/>.
    /// </summary>
    public Task<Result> RunInSerializableTransaction(Func<Task<Result>> operation, CancellationToken ct);
}
