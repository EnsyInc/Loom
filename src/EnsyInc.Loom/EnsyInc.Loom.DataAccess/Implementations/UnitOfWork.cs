using System.Data;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.DataAccess.Abstractions;

using EnsyNet.Core.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class UnitOfWork(LoomDbContext dbContext) : IUnitOfWork
{
    /// <summary>How many times an operation runs at most when the server keeps aborting its transaction.</summary>
    private const int MaxAttempts = 3;

    public async Task<Result> RunInTransaction(Func<Task<Result>> operation, CancellationToken ct)
        => (await RunOnce(operation, IsolationLevel.ReadCommitted, ct)).Result;

    public async Task<Result> RunInSerializableTransaction(Func<Task<Result>> operation, CancellationToken ct)
    {
        // Serializable transactions that check and then write deadlock by design when they race: one is chosen as the
        // victim and rolled back by the server. The repos turn the SqlException into an error result, so EF's execution
        // strategy never sees it to retry; rerun the whole operation here instead. The rerun starts after the winning
        // transaction released its locks, so it sees the winner's writes (e.g. a guard that passed before now fails).
        for (var attempt = 1; ; attempt++)
        {
            var (result, abortedByServer) = await RunOnce(operation, IsolationLevel.Serializable, ct);

            if (!abortedByServer)
            {
                return result;
            }

            if (attempt == MaxAttempts)
            {
                // Every attempt was a deadlock victim: report it as a conflict (409) rather than whatever
                // error the repo made of the SqlException, which would surface as a 500.
                return Result.FromError(new ConcurrencyConflictError());
            }
        }
    }

    private Task<(Result Result, bool AbortedByServer)> RunOnce(Func<Task<Result>> operation, IsolationLevel isolationLevel, CancellationToken ct)
    {
        // LoomDbContext is configured with EnableRetryOnFailure(), whose execution strategy
        // doesn't allow manually-opened transactions unless the whole attempt (including the
        // BeginTransactionAsync call) runs inside it — otherwise EF throws at runtime. Wrapping
        // here, rather than in each call site, keeps that constraint out of the service layer.
        var strategy = dbContext.Database.CreateExecutionStrategy();

        return strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(isolationLevel, ct);

            try
            {
                var result = await operation();

                if (result.HasError)
                {
                    if (IsAbortedByServer(transaction))
                    {
                        // Already rolled back; rolling back again would throw.
                        return (result, true);
                    }

                    await transaction.RollbackAsync(ct);
                    return (result, false);
                }

                await transaction.CommitAsync(ct);
                return (result, false);
            }
            catch (Exception)
            {
                // Not logged here: the exception still propagates and the Api's GlobalExceptionHandler
                // logs every unhandled exception it receives, so logging here too would double it up.
                if (!IsAbortedByServer(transaction))
                {
                    await transaction.RollbackAsync(ct);
                }

                throw;
            }
        });
    }

    /// <summary>
    /// Whether the server already rolled the transaction back (e.g. it was chosen as a deadlock victim, SQL error 1205):
    /// the ADO.NET transaction then no longer has a connection.
    /// </summary>
    private static bool IsAbortedByServer(IDbContextTransaction transaction)
        => transaction.GetDbTransaction().Connection is null;
}
