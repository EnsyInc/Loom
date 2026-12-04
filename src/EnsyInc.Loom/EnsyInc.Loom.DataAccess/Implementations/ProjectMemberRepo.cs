using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework;

using Microsoft.Extensions.Logging;

namespace EnsyInc.Loom.DataAccess.Implementations;

internal sealed class ProjectMemberRepo : BaseRepository<ProjectMemberEntity>, IProjectMemberRepo
{
    public ProjectMemberRepo(LoomDbContext dbContext, ILogger<ProjectMemberRepo> logger) : base(dbContext, dbContext.ProjectMembers, logger) { }
}
