using System.Linq.Expressions;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// The role → action matrix of ProjectAccess, the single place every project-scoped permission check goes through.
// ServiceTests drive it per endpoint; here every role is checked against every required role in one place.
public sealed class ProjectAccessTests
{
    private readonly Mock<IProjectMemberRepo> _memberRepoMock = new();
    private readonly ProjectAccess _sut;

    public ProjectAccessTests()
    {
        _sut = new ProjectAccess(_memberRepoMock.Object);
    }

    public static TheoryData<ProjectRole, ProjectRole, bool> RoleMatrix => new()
    {
        { ProjectRole.Viewer, ProjectRole.Viewer, true },
        { ProjectRole.Viewer, ProjectRole.Contributor, false },
        { ProjectRole.Viewer, ProjectRole.Admin, false },
        { ProjectRole.Contributor, ProjectRole.Viewer, true },
        { ProjectRole.Contributor, ProjectRole.Contributor, true },
        { ProjectRole.Contributor, ProjectRole.Admin, false },
        { ProjectRole.Admin, ProjectRole.Viewer, true },
        { ProjectRole.Admin, ProjectRole.Contributor, true },
        { ProjectRole.Admin, ProjectRole.Admin, true },
    };

    [Theory]
    [MemberData(nameof(RoleMatrix))]
    public void Check_Member_AllowedIfRoleAtLeastRequiredElseForbidden(ProjectRole role, ProjectRole required, bool allowed)
    {
        var result = ProjectAccess.Check(role, required);

        if (allowed)
        {
            Assert.False(result.HasError);
        }
        else
        {
            Assert.IsType<ForbiddenError>(result.Error);
        }
    }

    [Theory]
    [InlineData(ProjectRole.Viewer)]
    [InlineData(ProjectRole.Contributor)]
    [InlineData(ProjectRole.Admin)]
    public void Check_NonMember_FailsWithProjectNotFoundByDefault(ProjectRole required)
    {
        var result = ProjectAccess.Check(null, required);

        Assert.IsType<ProjectNotFoundError>(result.Error);
    }

    [Fact]
    public void Check_NonMember_FailsWithTheGivenNotFoundError()
    {
        var result = ProjectAccess.Check(null, ProjectRole.Viewer, new WorkItemNotFoundError());

        Assert.IsType<WorkItemNotFoundError>(result.Error);
    }

    [Theory]
    [MemberData(nameof(RoleMatrix))]
    public void CheckDelete_Member_ProceedsIfRoleAtLeastRequiredElseForbidden(ProjectRole role, ProjectRole required, bool allowed)
    {
        var result = ProjectAccess.CheckDelete(role, required);

        if (allowed)
        {
            Assert.True(result.Data);
        }
        else
        {
            Assert.IsType<ForbiddenError>(result.Error);
        }
    }

    [Theory]
    [InlineData(ProjectRole.Viewer)]
    [InlineData(ProjectRole.Contributor)]
    [InlineData(ProjectRole.Admin)]
    public void CheckDelete_NonMember_SucceedsWithoutProceeding(ProjectRole required)
    {
        var result = ProjectAccess.CheckDelete(null, required);

        Assert.False(result.HasError);
        Assert.False(result.Data);
    }

    [Theory]
    [MemberData(nameof(RoleMatrix))]
    public async Task Require_Member_UsesTheirMembershipRole(ProjectRole role, ProjectRole required, bool allowed)
    {
        var caller = new Caller(Guid.NewGuid(), IsSiteAdmin: false);
        var projectId = Guid.NewGuid();
        SetupMembership(new ProjectMemberEntity { ProjectId = projectId, UserId = caller.UserId, Role = role });

        var result = await _sut.Require(caller, projectId, required, CancellationToken.None);

        Assert.Equal(!allowed, result.HasError);
        if (!allowed)
        {
            Assert.IsType<ForbiddenError>(result.Error);
        }
    }

    [Fact]
    public async Task RequireView_NonMember_ReturnsProjectNotFound()
    {
        _memberRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<ProjectMemberEntity>(new EntityNotFoundError<ProjectMemberEntity>()));

        var result = await _sut.RequireView(new Caller(Guid.NewGuid(), IsSiteAdmin: false), Guid.NewGuid(), CancellationToken.None);

        Assert.IsType<ProjectNotFoundError>(result.Error);
    }

    [Fact]
    public async Task RequireAdmin_SiteAdmin_AllowedWithoutLookingUpMembership()
    {
        var result = await _sut.RequireAdmin(TestCallers.SiteAdmin, Guid.NewGuid(), CancellationToken.None);

        Assert.False(result.HasError);
        _memberRepoMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetEffectiveRole_RepoFails_ReturnsUnexpectedError()
    {
        _memberRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<ProjectMemberEntity>(new UnexpectedError()));

        var result = await _sut.GetEffectiveRole(new Caller(Guid.NewGuid(), IsSiteAdmin: false), Guid.NewGuid(), CancellationToken.None);

        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task GetVisibleProjects_SiteAdmin_IsUnrestricted()
    {
        var result = await _sut.GetVisibleProjects(TestCallers.SiteAdmin, CancellationToken.None);

        Assert.True(result.Data!.IsUnrestricted);
        Assert.True(result.Data.CanSee(Guid.NewGuid()));
        _memberRepoMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetVisibleProjects_User_OnlyTheirMembershipsProjects()
    {
        var caller = new Caller(Guid.NewGuid(), IsSiteAdmin: false);
        var memberOf = Guid.NewGuid();
        _memberRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<ProjectMemberEntity>>([new ProjectMemberEntity { ProjectId = memberOf, UserId = caller.UserId, Role = ProjectRole.Viewer }]));

        var result = await _sut.GetVisibleProjects(caller, CancellationToken.None);

        Assert.False(result.Data!.IsUnrestricted);
        Assert.True(result.Data.CanSee(memberOf));
        Assert.False(result.Data.CanSee(Guid.NewGuid()));
    }

    private void SetupMembership(ProjectMemberEntity membership)
        => _memberRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(membership));
}
