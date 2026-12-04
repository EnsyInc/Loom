using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemRevisionRepo : BaseRepository<WorkItemRevisionEntity>, IWorkItemRevisionRepo
{
    public WorkItemRevisionRepo(LoomDbContext dbContext, ILogger<WorkItemRevisionRepo> logger) : base(dbContext, dbContext.WorkItemRevisions, logger) { }
}
