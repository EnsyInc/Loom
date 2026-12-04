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

// Only covers a scenario ServiceTests (black-box, against a real running instance) can't reach:
// SetFieldValue's history write failing after the value was saved, inside the same transaction (so
// the transaction rolls the value back rather than committing it unrecorded).
public sealed class WorkItemFieldsServiceTests
{
    private readonly Mock<IWorkItemFieldRepo> _fieldValueRepoMock = new();
    private readonly Mock<IWorkItemRepo> _workItemRepoMock = new();
    private readonly Mock<ITplWorkItemFieldRepo> _tplFieldRepoMock = new();
    private readonly Mock<ITplWorkItemFieldOptionRepo> _tplFieldOptionRepoMock = new();
    private readonly Mock<IUserRepo> _userRepoMock = new();
    private readonly Mock<IWorkItemRevisionRepo> _revisionRepoMock = new();
    private readonly Mock<IWorkItemRevisionChangeRepo> _revisionChangeRepoMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly WorkItemFieldsService _sut;

    private bool _inTransaction;

    public WorkItemFieldsServiceTests()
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

        _sut = new WorkItemFieldsService(
            _fieldValueRepoMock.Object,
            _workItemRepoMock.Object,
            _tplFieldRepoMock.Object,
            _tplFieldOptionRepoMock.Object,
            _userRepoMock.Object,
            _unitOfWorkMock.Object,
            new WorkItemHistoryWriter(_revisionRepoMock.Object, _revisionChangeRepoMock.Object),
            new ProjectAccess(new Mock<IProjectMemberRepo>().Object));
    }

    [Fact]
    public async Task SetFieldValue_HistoryWriteFailsAfterInsert_ReturnsUnexpectedErrorWithBothInsideTransaction()
    {
        var typeId = Guid.NewGuid();
        var workItem = new WorkItemEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = Guid.NewGuid(),
            TypeId = typeId,
            StatusId = Guid.NewGuid(),
            CreatedById = Guid.NewGuid(),
            Number = 1,
            Title = "Item",
        };
        var field = new TplWorkItemFieldEntity { Id = Guid.NewGuid(), TypeId = typeId, Key = "notes", Label = "Notes", DataType = WorkItemFieldDataType.Text, Required = false };
        _workItemRepoMock.Setup(r => r.GetById(workItem.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(workItem));
        _tplFieldRepoMock.Setup(r => r.GetById(field.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(field));
        _fieldValueRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<WorkItemFieldEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<WorkItemFieldEntity>(new EntityNotFoundError<WorkItemFieldEntity>()));
        _fieldValueRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemFieldEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((WorkItemFieldEntity e, CancellationToken _) =>
            {
                Assert.True(_inTransaction, "The value insert must run inside the transaction.");
                return Result.Ok(e with { Id = Guid.NewGuid() });
            });
        _revisionRepoMock.Setup(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "The history write must run inside the value's transaction.");
                return Result.FromError<WorkItemRevisionEntity>(new UnexpectedError());
            });

        var value = new WorkItemField { WorkItemId = workItem.Id, FieldId = field.Id, ValueText = "Some notes" };
        var result = await _sut.SetFieldValue(TestCallers.SiteAdmin, value, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
        _revisionRepoMock.Verify(r => r.Insert(It.IsAny<WorkItemRevisionEntity>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
