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

// Only covers scenarios ServiceTests (black-box, against a real running instance) can't reach:
// - CreateWorkItem: the counter increment and inserts running inside the one transaction, the
//   number coming from the re-read counter, and a failure after the increment surfacing as an
//   error (so the transaction rolls the increment and item back rather than committing a partial write).
// - Update/TransitionStatus/SetParent: the update failing after a successful existence pre-check
//   (the row vanishes in between).
// - SetParent: an ancestor vanishing mid-walk during the cycle check.
// - SoftDeleteWorkItem: orphaning a child, removing the item's links, or ending its sprint stint
//   failing after the item itself was deleted (so the transaction rolls the delete back).
// - SetSprint: opening the new sprint stint failing after the item was moved (so the transaction
//   rolls the move back rather than leaving the item in a sprint with no membership row).
// - A history write failing after the mutation succeeded, inside the same transaction (so the
//   transaction rolls the mutation back rather than committing it unrecorded).
public sealed class WorkItemsServiceTests
{
    private readonly Mock<IWorkItemRepo> _workItemRepoMock = new();
    private readonly Mock<IWorkItemFieldRepo> _fieldValueRepoMock = new();
    private readonly Mock<IProjectRepo> _projectRepoMock = new();
    private readonly Mock<IProjectWorkItemTypeRepo> _projectTypeRepoMock = new();
    private readonly Mock<ITplWorkItemRepo> _typeRepoMock = new();
    private readonly Mock<ITplWorkItemStatusRepo> _statusRepoMock = new();
    private readonly Mock<ITplWorkItemFieldRepo> _tplFieldRepoMock = new();
    private readonly Mock<ITplWorkItemFieldOptionRepo> _tplFieldOptionRepoMock = new();
    private readonly Mock<IStatusTransitionRepo> _transitionRepoMock = new();
    private readonly Mock<IUserRepo> _userRepoMock = new();
    private readonly Mock<IWorkItemRelRepo> _relRepoMock = new();
    private readonly Mock<IWorkItemRelTypeRepo> _relTypeRepoMock = new();
    private readonly Mock<ISprintRepo> _sprintRepoMock = new();
    private readonly Mock<ISprintWorkItemRepo> _sprintWorkItemRepoMock = new();
    private readonly Mock<IWorkItemRevisionRepo> _revisionRepoMock = new();
    private readonly Mock<IWorkItemRevisionChangeRepo> _revisionChangeRepoMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly WorkItemsService _sut;

    private bool _inTransaction;

    public WorkItemsServiceTests()
    {
        // Snapshot lookups find nothing and history writes succeed, unless a test says otherwise.
        _statusRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<TplWorkItemStatusEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<TplWorkItemStatusEntity>()));
        _userRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<UserEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<UserEntity>()));
        _projectRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<ProjectEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<ProjectEntity>()));
        // Every item's project is live (a site admin's reads check it).
        _projectRepoMock.Setup(r => r.GetById(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => Result.Ok(new ProjectEntity { Id = id, Name = "Project", Key = "PRJ", NextItemNumber = 1 }));
        _relRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemRelEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<WorkItemRelEntity>()));
        _sprintRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<SprintEntity>()));
        _sprintWorkItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintWorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<SprintWorkItemEntity>()));
        _revisionRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkItemRevisionEntity e, CancellationToken _) => Result.Ok(e with { Id = Guid.NewGuid() }));
        _revisionChangeRepoMock.Setup(r => r.Insert(It.IsAny<IEnumerable<WorkItemRevisionChangeEntity>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<WorkItemRevisionChangeEntity> e, CancellationToken _) => Result.Ok(e));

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

        _sut = new WorkItemsService(
            _workItemRepoMock.Object,
            _fieldValueRepoMock.Object,
            _projectRepoMock.Object,
            _projectTypeRepoMock.Object,
            _typeRepoMock.Object,
            _statusRepoMock.Object,
            _tplFieldRepoMock.Object,
            _tplFieldOptionRepoMock.Object,
            _transitionRepoMock.Object,
            _userRepoMock.Object,
            _relRepoMock.Object,
            _relTypeRepoMock.Object,
            _sprintRepoMock.Object,
            _unitOfWorkMock.Object,
            new WorkItemHistoryWriter(_revisionRepoMock.Object, _revisionChangeRepoMock.Object),
            new SprintMembershipWriter(_sprintWorkItemRepoMock.Object),
            new ProjectAccess(new Mock<IProjectMemberRepo>().Object));
    }

    private static WorkItemEntity CreateWorkItemEntity(Guid? id = null, Guid? projectId = null, Guid? parentId = null)
        => new()
        {
            Id = id ?? Guid.NewGuid(),
            ProjectId = projectId ?? Guid.NewGuid(),
            TypeId = Guid.NewGuid(),
            StatusId = Guid.NewGuid(),
            ParentId = parentId,
            CreatedById = Guid.NewGuid(),
            Number = 1,
            Title = "Item",
        };

    private static ProjectEntity CreateProjectEntity(Guid id, int nextItemNumber)
        => new() { Id = id, Name = "Roadmap", Key = "RM", NextItemNumber = nextItemNumber };

    /// <summary>Sets up every pre-transaction check of CreateWorkItem to pass.</summary>
    private (WorkItem Item, Guid InitialStatusId) SetupCreatePrechecksPass(int nextItemNumberAfterIncrement, IEnumerable<TplWorkItemFieldEntity>? typeFields = null)
    {
        var projectId = Guid.NewGuid();
        var typeId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var initialStatusId = Guid.NewGuid();

        // First read is the existence pre-check; the second is the re-read inside the transaction after the increment.
        _projectRepoMock.SetupSequence(r => r.GetById(projectId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(CreateProjectEntity(projectId, nextItemNumberAfterIncrement - 1)))
            .ReturnsAsync(Result.Ok(CreateProjectEntity(projectId, nextItemNumberAfterIncrement)));
        _projectTypeRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<ProjectWorkItemTypeEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<ProjectWorkItemTypeEntity>>([new ProjectWorkItemTypeEntity { Id = Guid.NewGuid(), ProjectId = projectId, TypeId = typeId }]));
        _typeRepoMock.Setup(r => r.GetById(typeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(new TplWorkItemEntity { Id = typeId, Name = "Bug", InitialStatusId = initialStatusId }));
        _userRepoMock.Setup(r => r.GetById(creatorId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(new UserEntity { Id = creatorId, EntraObjectId = "oid", FirstName = "First", LastName = "Last", Email = "user@example.com" }));
        _tplFieldRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<TplWorkItemFieldEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(typeFields ?? []));
        _projectRepoMock.Setup(r => r.Update(projectId, It.IsAny<Action<EntityUpdates<ProjectEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "The counter increment must run inside the transaction.");
                return Result.Ok();
            });

        var item = new WorkItem
        {
            ProjectId = projectId,
            TypeId = typeId,
            StatusId = Guid.Empty,
            CreatedById = creatorId,
            Number = 0,
            Title = "New item",
        };

        return (item, initialStatusId);
    }

    [Fact]
    public async Task CreateWorkItem_ValidItem_InsertsInsideTransactionWithNumberFromReReadCounterAndInitialStatus()
    {
        var (item, initialStatusId) = SetupCreatePrechecksPass(nextItemNumberAfterIncrement: 8);
        WorkItemEntity? inserted = null;
        _workItemRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkItemEntity e, CancellationToken _) =>
            {
                Assert.True(_inTransaction, "The item insert must run inside the transaction.");
                inserted = e with { Id = Guid.NewGuid() };
                return Result.Ok(inserted);
            });

        var result = await _sut.CreateWorkItem(TestCallers.SiteAdmin, item, [], CancellationToken.None);

        Assert.False(result.HasError);
        Assert.NotNull(inserted);
        Assert.Equal(7, inserted.Number);
        Assert.Equal(initialStatusId, inserted.StatusId);
        _projectRepoMock.Verify(r => r.Update(item.ProjectId, It.IsAny<Action<EntityUpdates<ProjectEntity>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateWorkItem_ItemInsertFailsAfterIncrement_ReturnsUnexpectedError()
    {
        var (item, _) = SetupCreatePrechecksPass(nextItemNumberAfterIncrement: 2);
        _workItemRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<WorkItemEntity>(new UniqueConstraintViolationError(new InvalidOperationException())));

        var result = await _sut.CreateWorkItem(TestCallers.SiteAdmin, item, [], CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task CreateWorkItem_FieldValuesInsertFailsAfterItemInsert_ReturnsUnexpectedError()
    {
        var field = new TplWorkItemFieldEntity { Id = Guid.NewGuid(), TypeId = Guid.NewGuid(), Key = "notes", Label = "Notes", DataType = WorkItemFieldDataType.Text, Required = false };
        var (item, _) = SetupCreatePrechecksPass(nextItemNumberAfterIncrement: 2, typeFields: [field]);
        _workItemRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkItemEntity e, CancellationToken _) => Result.Ok(e with { Id = Guid.NewGuid() }));
        _fieldValueRepoMock.Setup(r => r.Insert(It.IsAny<IEnumerable<WorkItemFieldEntity>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<IEnumerable<WorkItemFieldEntity>>(new UnexpectedError()));

        var fieldValue = new WorkItemField { WorkItemId = Guid.Empty, FieldId = field.Id, ValueText = "Some notes" };
        var result = await _sut.CreateWorkItem(TestCallers.SiteAdmin, item, [fieldValue], CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task UpdateWorkItem_UpdateFailsAfterSuccessfulPrecheck_ReturnsWorkItemNotFoundError()
    {
        var entity = CreateWorkItemEntity();
        _workItemRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _workItemRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.UpdateWorkItem(TestCallers.SiteAdmin, entity.Id, "New title", null, null, null, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<WorkItemNotFoundError>(result.Error);
    }

    [Fact]
    public async Task UpdateWorkItem_HistoryWriteFailsAfterUpdate_ReturnsUnexpectedErrorWithBothInsideTransaction()
    {
        var entity = CreateWorkItemEntity();
        _workItemRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _workItemRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "The update must run inside the transaction.");
                return Result.Ok();
            });
        _revisionRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "The history write must run inside the update's transaction.");
                return Result.FromError<WorkItemRevisionEntity>(new UnexpectedError());
            });

        var result = await _sut.UpdateWorkItem(TestCallers.SiteAdmin, entity.Id, "New title", null, null, null, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
        _revisionRepoMock.Verify(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TransitionStatus_UpdateFailsAfterSuccessfulPrecheck_ReturnsWorkItemNotFoundError()
    {
        var entity = CreateWorkItemEntity();
        var newStatusId = Guid.NewGuid();
        _workItemRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _transitionRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<StatusTransitionEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<StatusTransitionEntity>>([new StatusTransitionEntity { Id = Guid.NewGuid(), TypeId = entity.TypeId, FromStatusId = entity.StatusId, ToStatusId = newStatusId }]));
        _workItemRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.TransitionStatus(TestCallers.SiteAdmin, entity.Id, newStatusId, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<WorkItemNotFoundError>(result.Error);
    }

    [Fact]
    public async Task SetParent_UpdateFailsAfterSuccessfulPrecheck_ReturnsWorkItemNotFoundError()
    {
        var entity = CreateWorkItemEntity();
        var parent = CreateWorkItemEntity(projectId: entity.ProjectId);
        _workItemRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _workItemRepoMock.Setup(r => r.GetById(parent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(parent));
        _workItemRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.SetParent(TestCallers.SiteAdmin, entity.Id, parent.Id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<WorkItemNotFoundError>(result.Error);
    }

    [Fact]
    public async Task SetParent_AncestorVanishesDuringCycleWalk_TreatsChainAsEndedAndSetsParent()
    {
        var vanishedGrandparentId = Guid.NewGuid();
        var entity = CreateWorkItemEntity();
        var parent = CreateWorkItemEntity(projectId: entity.ProjectId, parentId: vanishedGrandparentId);
        _workItemRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _workItemRepoMock.Setup(r => r.GetById(parent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(parent));
        _workItemRepoMock.Setup(r => r.GetById(vanishedGrandparentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<WorkItemEntity>(new EntityNotFoundError<WorkItemEntity>()));
        _workItemRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());

        var result = await _sut.SetParent(TestCallers.SiteAdmin, entity.Id, parent.Id, CancellationToken.None);

        Assert.False(result.HasError);
        Assert.Equal(parent.Id, result.Data.ParentId);
    }

    [Fact]
    public async Task SoftDeleteWorkItem_OrphaningChildFails_ReturnsUnexpectedError()
    {
        var id = Guid.NewGuid();
        var child = CreateWorkItemEntity(parentId: id);
        _workItemRepoMock.Setup(r => r.GetById(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(CreateWorkItemEntity(id)));
        _workItemRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());
        _workItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<WorkItemEntity>>([child]));
        _workItemRepoMock.Setup(r => r.Update(child.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.SoftDeleteWorkItem(TestCallers.SiteAdmin, id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task SoftDeleteWorkItem_EndingSprintStintFails_ReturnsUnexpectedError()
    {
        var id = Guid.NewGuid();
        var stint = new SprintWorkItemEntity { Id = Guid.NewGuid(), SprintId = Guid.NewGuid(), WorkItemId = id, JoinedAt = DateTime.UtcNow };
        _workItemRepoMock.Setup(r => r.GetById(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(CreateWorkItemEntity(id)));
        _workItemRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());
        _sprintWorkItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<SprintWorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<SprintWorkItemEntity>>([stint]));
        _sprintWorkItemRepoMock.Setup(r => r.Update(stint.Id, It.IsAny<Action<EntityUpdates<SprintWorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Ending the stint must run inside the delete's transaction.");
                return Result.FromError(new UpdateOperationFailedError());
            });

        var result = await _sut.SoftDeleteWorkItem(TestCallers.SiteAdmin, id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task SetSprint_OpeningNewStintFails_ReturnsUnexpectedErrorWithMoveInsideTransaction()
    {
        var entity = CreateWorkItemEntity();
        var sprint = new SprintEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = entity.ProjectId,
            Name = "Sprint 1",
            StartDate = new DateOnly(2026, 1, 5),
            EndDate = new DateOnly(2026, 1, 16),
            State = SprintState.Planned,
        };
        _workItemRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _sprintRepoMock.Setup(r => r.GetById(sprint.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(sprint));
        _workItemRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "The item update must run inside the transaction.");
                return Result.Ok();
            });
        _sprintWorkItemRepoMock.Setup(r => r.Insert(It.IsAny<SprintWorkItemEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Opening the stint must run inside the item update's transaction.");
                return Result.FromError<SprintWorkItemEntity>(new UniqueConstraintViolationError(new InvalidOperationException()));
            });

        var result = await _sut.SetSprint(TestCallers.SiteAdmin, entity.Id, sprint.Id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
        _revisionRepoMock.Verify(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SoftDeleteWorkItem_RemovingLinksFails_ReturnsUnexpectedError()
    {
        var id = Guid.NewGuid();
        _workItemRepoMock.Setup(r => r.GetById(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(CreateWorkItemEntity(id)));
        _workItemRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());
        _workItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<WorkItemEntity>()));
        _fieldValueRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<WorkItemFieldEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new BulkDeleteOperationFailedError()));
        _relRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<WorkItemRelEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new UnexpectedError()));

        var result = await _sut.SoftDeleteWorkItem(TestCallers.SiteAdmin, id, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }
}
