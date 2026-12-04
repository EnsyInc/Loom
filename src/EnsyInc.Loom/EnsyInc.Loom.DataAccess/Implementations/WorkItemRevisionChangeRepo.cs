using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemRevisionChangeRepo : BaseRepository<WorkItemRevisionChangeEntity>, IWorkItemRevisionChangeRepo
{
    public WorkItemRevisionChangeRepo(LoomDbContext dbContext, ILogger<WorkItemRevisionChangeRepo> logger) : base(dbContext, dbContext.WorkItemRevisionChanges, logger) { }
}
