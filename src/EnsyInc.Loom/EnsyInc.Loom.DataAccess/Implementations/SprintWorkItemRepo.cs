using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class SprintWorkItemRepo : BaseRepository<SprintWorkItemEntity>, ISprintWorkItemRepo
{
    public SprintWorkItemRepo(LoomDbContext dbContext, ILogger<SprintWorkItemRepo> logger) : base(dbContext, dbContext.SprintWorkItems, logger) { }
}
