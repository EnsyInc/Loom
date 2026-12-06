using System.Linq.Expressions;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;
using EnsyNet.DataAccess.Abstractions.Models;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers races ServiceTests (black-box, against a real running instance) can't reach: the
// sprint vanishing between the existence pre-check and the update, another sprint in the
// project being started between the "no active sprint" check and the update, and a close failing
// partway through settling its items (so the transaction rolls the whole close back).
public sealed class SprintsServiceTests
{
    private readonly Mock<ISprintRepo> _sprintRepoMock = new();
    private readonly Mock<IProjectRepo> _projectRepoMock = new();
    private readonly Mock<IWorkItemRepo> _workItemRepoMock = new();
    private readonly Mock<ITplWorkItemStatusRepo> _statusRepoMock = new();
    private readonly Mock<ISprintWorkItemRepo> _sprintWorkItemRepoMock = new();
    private readonly Mock<IWorkItemRevisionRepo> _revisionRepoMock = new();
    private readonly Mock<IWorkItemRevisionChangeRepo> _revisionChangeRepoMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly SprintsService _sut;

    private bool _inTransaction;

    public SprintsServiceTests()
    {
        _sprintWorkItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintWorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<SprintWorkItemEntity>()));

        _unitOfWorkMock.Setup(u => u.RunInTransaction(It.IsAny<Func<Task<Result>>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Func<Task<Result>> operation, CancellationToken _) =>
            {
                _inTransaction = true;
                try
                {
                    return await operation();
                }
                finally
                {
                    _inTransaction = false;
                }
            });

        _sut = new SprintsService(
            _sprintRepoMock.Object,
            _projectRepoMock.Object,
            _workItemRepoMock.Object,
            _statusRepoMock.Object,
            _unitOfWorkMock.Object,
            new WorkItemHistoryWriter(_revisionRepoMock.Object, _revisionChangeRepoMock.Object),
            new SprintMembershipWriter(_sprintWorkItemRepoMock.Object),
            new ProjectAccess(new Mock<IProjectMemberRepo>().Object));
    }

    private static SprintEntity CreateEntity(SprintState state = SprintState.Planned)
        => new()
        {
            Id = Guid.NewGuid(),
            ProjectId = Guid.NewGuid(),
            Name = "Sprint 1",
            StartDate = new DateOnly(2026, 1, 5),
            EndDate = new DateOnly(2026, 1, 16),
            State = state,
        };

    [Fact]
    public async Task UpdateSprint_UpdateFailsAfterSuccessfulPrecheck_ReturnsSprintNotFoundError()
    {
        var entity = CreateEntity();
        _sprintRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _sprintRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<SprintEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.UpdateSprint(TestCallers.SiteAdmin, entity.Id, "Renamed", entity.StartDate, entity.EndDate, null, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<SprintNotFoundError>(result.Error);
    }

    [Fact]
    public async Task StartSprint_AnotherSprintStartedAfterCheck_ReturnsActiveSprintExistsError()
    {
        var entity = CreateEntity();
        var otherActive = CreateEntity(SprintState.Active) with { ProjectId = entity.ProjectId };
        _sprintRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _sprintRepoMock.SetupSequence(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<SprintEntity>>([]))
            .ReturnsAsync(Result.Ok<IEnumerable<SprintEntity>>([otherActive]));
        _sprintRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<SprintEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UniqueConstraintViolationError(new InvalidOperationException())));

        var result = await _sut.StartSprint(TestCallers.SiteAdmin, entity.Id, CancellationToken.None);

        Assert.True(result.HasError);
        var error = Assert.IsType<ActiveSprintExistsError>(result.Error);
        Assert.Equal(otherActive.Id, error.ActiveSprintId);
    }

    [Fact]
    public async Task CloseSprint_CarryingOverItemFailsAfterSprintClosed_ReturnsUnexpectedErrorWithBothInsideTransaction()
    {
        var entity = CreateEntity(SprintState.Active);
        var next = CreateEntity() with { ProjectId = entity.ProjectId };
        var status = new TplWorkItemStatusEntity { Id = Guid.NewGuid(), Name = "To Do", Category = StatusCategory.ToDo };
        var item = new WorkItemEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = entity.ProjectId,
            TypeId = Guid.NewGuid(),
            StatusId = status.Id,
            SprintId = entity.Id,
            CreatedById = Guid.NewGuid(),
            Number = 1,
            Title = "Unfinished",
        };
        _sprintRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _sprintRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<SprintEntity>>([next]));
        _workItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<WorkItemEntity>>([item]));
        _statusRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<TplWorkItemStatusEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<TplWorkItemStatusEntity>>([status]));
        _sprintRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<SprintEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Closing the sprint must run inside the transaction.");
                return Result.Ok();
            });
        _workItemRepoMock.Setup(r => r.Update(item.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Carrying the item over must run inside the sprint close's transaction.");
                return Result.FromError(new UpdateOperationFailedError());
            });

        var result = await _sut.CloseSprint(TestCallers.SiteAdmin, entity.Id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
        _sprintWorkItemRepoMock.Verify(r => r.Insert(It.IsAny<SprintWorkItemEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        _revisionRepoMock.Verify(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseSprint_UpdateFailsAfterSuccessfulPrecheck_ReturnsSprintNotFoundError()
    {
        var entity = CreateEntity(SprintState.Active);
        _sprintRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _sprintRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<SprintEntity>()));
        _workItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<WorkItemEntity>()));
        _statusRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<TplWorkItemStatusEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<TplWorkItemStatusEntity>()));
        _sprintRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<SprintEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.CloseSprint(TestCallers.SiteAdmin, entity.Id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<SprintNotFoundError>(result.Error);
    }
}
