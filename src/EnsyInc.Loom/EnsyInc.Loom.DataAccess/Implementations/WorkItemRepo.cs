using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.EntityFramework;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemRepo : BaseRepository<WorkItemEntity>, IWorkItemRepo
{
    private readonly LoomDbContext _dbContext;
    private readonly ILogger<WorkItemRepo> _logger;

    public WorkItemRepo(LoomDbContext dbContext, ILogger<WorkItemRepo> logger) : base(dbContext, dbContext.WorkItems, logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<Result<Guid?>> GetProjectIdIncludingDeleted(Guid id, CancellationToken ct)
    {
        try
        {
            // The base entity configuration filters out soft-deleted rows; this read needs them too.
            var projectId = await _dbContext.WorkItems
                .IgnoreQueryFilters()
                .Where(w => w.Id == id)
                .Select(w => (Guid?)w.ProjectId)
                .FirstOrDefaultAsync(ct);

            return Result.Ok(projectId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to get the project of work item {WorkItemId}.", id);
            return Result.FromError<Guid?>(new UnexpectedError());
        }
    }
}
