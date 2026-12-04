using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class SavedQueryRepo : BaseRepository<SavedQueryEntity>, ISavedQueryRepo
{
    public SavedQueryRepo(LoomDbContext dbContext, ILogger<SavedQueryRepo> logger) : base(dbContext, dbContext.SavedQueries, logger) { }
}
