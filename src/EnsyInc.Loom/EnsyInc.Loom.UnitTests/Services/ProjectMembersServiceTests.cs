using System.Linq.Expressions;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;
using EnsyNet.DataAccess.Abstractions.Models;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers what ServiceTests (black-box, against a real running instance) can't reach: SetMember's insert racing
// with a concurrent request adding the same user, which it resolves by applying the role to the winner's membership.
public sealed class ProjectMembersServiceTests
{
    private readonly Mock<IProjectRepo> _projectRepoMock = new();
    private readonly Mock<IProjectMemberRepo> _memberRepoMock = new();
    private readonly Mock<IUserRepo> _userRepoMock = new();
    private readonly ProjectMembersService _sut;

    public ProjectMembersServiceTests()
    {
        _sut = new ProjectMembersService(_projectRepoMock.Object, _memberRepoMock.Object, _userRepoMock.Object, new Mock<IUnitOfWork>().Object, new ProjectAccess(_memberRepoMock.Object));
    }

    [Fact]
    public async Task SetMember_InsertRacesWithConcurrentAdd_UpdatesTheWinnersMembership()
    {
        var projectId = Guid.NewGuid();
        var user = new UserEntity { Id = Guid.NewGuid(), EntraObjectId = "oid", FirstName = "First", LastName = "Last", Email = "user@example.com" };
        var winner = new ProjectMemberEntity { Id = Guid.NewGuid(), ProjectId = projectId, UserId = user.Id, Role = ProjectRole.Viewer };
        _projectRepoMock.Setup(r => r.GetById(projectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(new ProjectEntity { Id = projectId, Name = "Roadmap", Key = "RM", NextItemNumber = 1 }));
        _userRepoMock.Setup(r => r.GetById(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(user));
        _memberRepoMock.SetupSequence(r => r.GetByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<ProjectMemberEntity>(new EntityNotFoundError<ProjectMemberEntity>()))
            .ReturnsAsync(Result.Ok(winner));
        _memberRepoMock.Setup(r => r.Insert(It.IsAny<ProjectMemberEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<ProjectMemberEntity>(new UniqueConstraintViolationError(new InvalidOperationException())));
        _memberRepoMock.Setup(r => r.Update(winner.Id, It.IsAny<Action<EntityUpdates<ProjectMemberEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());

        var result = await _sut.SetMember(TestCallers.SiteAdmin, projectId, user.Id, ProjectRole.Contributor, CancellationToken.None);

        Assert.False(result.HasError);
        Assert.Equal(winner.Id, result.Data!.Member.Id);
        Assert.Equal(ProjectRole.Contributor, result.Data.Member.Role);
        _memberRepoMock.Verify(r => r.Update(winner.Id, It.IsAny<Action<EntityUpdates<ProjectMemberEntity>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
