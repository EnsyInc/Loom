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

// Only covers a scenario ServiceTests (black-box, against a real running instance) can't reach:
// the update failing after a successful existence pre-check (the row vanishes in between).
public sealed class WorkItemRelTypesServiceTests
{
    private readonly Mock<IWorkItemRelTypeRepo> _relTypeRepoMock = new();
    private readonly Mock<IWorkItemRelRepo> _relRepoMock = new();
    private readonly WorkItemRelTypesService _sut;

    public WorkItemRelTypesServiceTests()
    {
        _sut = new WorkItemRelTypesService(_relTypeRepoMock.Object, _relRepoMock.Object);
    }

    [Fact]
    public async Task UpdateRelType_UpdateFailsAfterSuccessfulPrecheck_ReturnsWorkItemRelTypeNotFoundError()
    {
        var entity = new WorkItemRelTypeEntity { Id = Guid.NewGuid(), Name = "blocks", InverseName = "is blocked by" };
        _relTypeRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _relTypeRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<WorkItemRelTypeEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.UpdateRelType(TestCallers.SiteAdmin, entity.ToCoreModel() with { Name = "renamed" }, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<WorkItemRelTypeNotFoundError>(result.Error);
    }
}
