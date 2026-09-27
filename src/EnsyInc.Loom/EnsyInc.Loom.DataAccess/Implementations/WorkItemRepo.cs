using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemRepo : BaseRepository<WorkItemEntity>, IWorkItemRepo
{
    public WorkItemRepo(LoomDbContext dbContext, ILogger<WorkItemRepo> logger) : base(dbContext, dbContext.WorkItems, logger) { }
}
