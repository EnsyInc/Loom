using System.Linq.Expressions;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;
using EnsyNet.DataAccess.Abstractions.Models;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers scenarios ServiceTests (black-box, against a real running instance) can't reach: the update failing
// after a successful existence pre-check, and CreateProject / SoftDeleteProject failing partway (so the transaction
// rolls back).
public sealed class ProjectsServiceTests
{
    private readonly Mock<IProjectRepo> _projectRepoMock = new();
    private readonly Mock<IProjectWorkItemTypeRepo> _projectTypeRepoMock = new();
    private readonly Mock<ISprintRepo> _sprintRepoMock = new();
    private readonly Mock<ISavedQueryRepo> _savedQueryRepoMock = new();
    private readonly Mock<IProjectMemberRepo> _memberRepoMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly ProjectsService _sut;

    public ProjectsServiceTests()
    {
        _unitOfWorkMock.Setup(u => u.RunInTransaction(It.IsAny<Func<Task<Result>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<Result>> operation, CancellationToken _) => operation());

        _sut = new ProjectsService(_projectRepoMock.Object, _projectTypeRepoMock.Object, _sprintRepoMock.Object, _savedQueryRepoMock.Object, _memberRepoMock.Object, _unitOfWorkMock.Object, new ProjectAccess(_memberRepoMock.Object));
    }

    private static ProjectEntity CreateEntity(Guid? id = null, string name = "Roadmap")
        => new()
        {
            Id = id ?? Guid.NewGuid(),
            Name = name,
            Key = "RM",
            NextItemNumber = 1,
        };

    [Fact]
    public async Task UpdateProject_UpdateFailsAfterSuccessfulPrecheck_ReturnsProjectNotFoundError()
    {
        var entity = CreateEntity();
        var project = entity.ToCoreModel();
        _projectRepoMock.Setup(r => r.GetById(project.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _projectRepoMock.Setup(r => r.Update(project.Id, It.IsAny<Action<EntityUpdates<ProjectEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.UpdateProject(TestCallers.SiteAdmin, project.Id, project.Name, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<ProjectNotFoundError>(result.Error);
    }

    [Fact]
    public async Task CreateProject_CreatorMembershipInsertFails_ReturnsUnexpectedErrorFromTransaction()
    {
        var entity = CreateEntity();
        var inTransaction = false;
        _unitOfWorkMock.Setup(u => u.RunInTransaction(It.IsAny<Func<Task<Result>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<Task<Result>> operation, CancellationToken _) =>
            {
                inTransaction = true;
                try
                {
                    return await operation();
                }
                finally
                {
                    inTransaction = false;
                }
            });
        _projectRepoMock.Setup(r => r.Insert(It.IsAny<ProjectEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(inTransaction, "Inserting the project must run inside the transaction.");
                return Result.Ok(entity);
            });
        _memberRepoMock.Setup(r => r.Insert(It.IsAny<ProjectMemberEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(inTransaction, "Adding the creator as Admin must run inside the project insert's transaction.");
                return Result.FromError<ProjectMemberEntity>(new UnexpectedError());
            });

        var result = await _sut.CreateProject(TestCallers.SiteAdmin, entity.ToCoreModel(), CancellationToken.None);

        // Returned as an error from RunInTransaction, which rolls the project's insert back.
        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task SoftDeleteProject_MembershipsDeleteFails_ReturnsUnexpectedErrorFromTransaction()
    {
        var id = Guid.NewGuid();
        _projectRepoMock.Setup(r => r.GetById(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(CreateEntity(id)));
        _projectRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());
        _projectTypeRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<ProjectWorkItemTypeEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new BulkDeleteOperationFailedError()));
        _sprintRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<SprintEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new BulkDeleteOperationFailedError()));
        _savedQueryRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<SavedQueryEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new BulkDeleteOperationFailedError()));
        _memberRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new UnexpectedError()));

        var result = await _sut.SoftDeleteProject(TestCallers.SiteAdmin, id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }
}
