using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemRelTypeRepo : BaseRepository<WorkItemRelTypeEntity>, IWorkItemRelTypeRepo
{
    public WorkItemRelTypeRepo(LoomDbContext dbContext, ILogger<WorkItemRelTypeRepo> logger) : base(dbContext, dbContext.WorkItemRelTypes, logger) { }
}
