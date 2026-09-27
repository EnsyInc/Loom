using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class WorkItemFieldRepo : BaseRepository<WorkItemFieldEntity>, IWorkItemFieldRepo
{
    public WorkItemFieldRepo(LoomDbContext dbContext, ILogger<WorkItemFieldRepo> logger) : base(dbContext, dbContext.WorkItemFields, logger) { }
}
