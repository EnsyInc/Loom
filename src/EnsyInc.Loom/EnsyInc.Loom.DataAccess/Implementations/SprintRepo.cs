using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class SprintRepo : BaseRepository<SprintEntity>, ISprintRepo
{
    public SprintRepo(LoomDbContext dbContext, ILogger<SprintRepo> logger) : base(dbContext, dbContext.Sprints, logger) { }
}
