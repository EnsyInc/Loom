using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemRelRepo : BaseRepository<WorkItemRelEntity>, IWorkItemRelRepo
{
    public WorkItemRelRepo(LoomDbContext dbContext, ILogger<WorkItemRelRepo> logger) : base(dbContext, dbContext.WorkItemRels, logger) { }
}
