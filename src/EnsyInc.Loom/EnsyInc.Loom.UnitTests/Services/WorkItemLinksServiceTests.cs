using System.Linq.Expressions;

using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers scenarios ServiceTests (black-box, against a real running instance) can't reach:
// - SoftDeleteLink's delete racing with a concurrent delete of the same link between the lookup and
//   the delete itself, which must be treated as success (idempotent), not surfaced as an error.
// - CreateLink's history write failing after the link was inserted, inside the same transaction (so
//   the transaction rolls the link back rather than committing it unrecorded).
public sealed class WorkItemLinksServiceTests
{
    private readonly Mock<IWorkItemRelRepo> _relRepoMock = new();
    private readonly Mock<IWorkItemRelTypeRepo> _relTypeRepoMock = new();
    private readonly Mock<IWorkItemRepo> _workItemRepoMock = new();
    private readonly Mock<IProjectRepo> _projectRepoMock = new();
    private readonly Mock<IWorkItemRevisionRepo> _revisionRepoMock = new();
    private readonly Mock<IWorkItemRevisionChangeRepo> _revisionChangeRepoMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly WorkItemLinksService _sut;

    private bool _inTransaction;

    public WorkItemLinksServiceTests()
    {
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

        // Snapshot lookups find nothing and history writes succeed, unless a test says otherwise.
        _relTypeRepoMock.Setup(r => r.GetById(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => Result.Ok(new WorkItemRelTypeEntity { Id = id, Name = "blocks", InverseName = "is blocked by" }));
        _workItemRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<WorkItemEntity>()));
        _projectRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<ProjectEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(Enumerable.Empty<ProjectEntity>()));
        _revisionRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkItemRevisionEntity e, CancellationToken _) => Result.Ok(e with { Id = Guid.NewGuid() }));
        _revisionChangeRepoMock.Setup(r => r.Insert(It.IsAny<IEnumerable<WorkItemRevisionChangeEntity>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<WorkItemRevisionChangeEntity> e, CancellationToken _) => Result.Ok(e));

        _sut = new WorkItemLinksService(
            _relRepoMock.Object,
            _relTypeRepoMock.Object,
            _workItemRepoMock.Object,
            _projectRepoMock.Object,
            _unitOfWorkMock.Object,
            new WorkItemHistoryWriter(_revisionRepoMock.Object, _revisionChangeRepoMock.Object),
            new ProjectAccess(new Mock<IProjectMemberRepo>().Object));
    }

    [Fact]
    public async Task SoftDeleteLink_DeleteRacesWithConcurrentDelete_ReturnsOk()
    {
        var link = new WorkItemRelEntity { Id = Guid.NewGuid(), TypeId = Guid.NewGuid(), SourceId = Guid.NewGuid(), TargetId = Guid.NewGuid() };
        _workItemRepoMock.Setup(r => r.GetById(link.SourceId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(new WorkItemEntity
            {
                Id = link.SourceId,
                ProjectId = Guid.NewGuid(),
                TypeId = Guid.NewGuid(),
                StatusId = Guid.NewGuid(),
                CreatedById = Guid.NewGuid(),
                Number = 1,
                Title = "Item",
            }));
        _relRepoMock.Setup(r => r.GetById(link.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(link));
        _relRepoMock.Setup(r => r.SoftDelete(link.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new DeleteOperationFailedError()));

        var result = await _sut.SoftDeleteLink(TestCallers.SiteAdmin, link.SourceId, link.Id, CancellationToken.None);

        Assert.False(result.HasError);
    }

    [Fact]
    public async Task CreateLink_HistoryWriteFailsAfterInsert_ReturnsUnexpectedErrorWithBothInsideTransaction()
    {
        _workItemRepoMock.Setup(r => r.GetById(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => Result.Ok(new WorkItemEntity
            {
                Id = id,
                ProjectId = Guid.NewGuid(),
                TypeId = Guid.NewGuid(),
                StatusId = Guid.NewGuid(),
                CreatedById = Guid.NewGuid(),
                Number = 1,
                Title = "Item",
            }));
        _relRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemRelEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkItemRelEntity e, CancellationToken _) =>
            {
                Assert.True(_inTransaction, "The link insert must run inside the transaction.");
                return Result.Ok(e with { Id = Guid.NewGuid() });
            });
        _revisionRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "The history write must run inside the link's transaction.");
                return Result.FromError<WorkItemRevisionEntity>(new UnexpectedError());
            });

        var result = await _sut.CreateLink(TestCallers.SiteAdmin, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
        _revisionRepoMock.Verify(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
