using EnsyInc.Loom.Core.Errors;
using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Mappers;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Abstractions;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;
using EnsyNet.DataAccess.Abstractions.Models;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers races ServiceTests (black-box, against a real running instance) can't reach: the saved
// query vanishing between the visibility/ownership check and the update or delete.
public sealed class SavedQueriesServiceTests
{
    private readonly Mock<ISavedQueryRepo> _savedQueryRepoMock = new();
    private readonly Mock<IProjectRepo> _projectRepoMock = new();
    private readonly Mock<IWorkItemQueriesService> _queriesServiceMock = new();
    private readonly SavedQueriesService _sut;

    public SavedQueriesServiceTests()
    {
        _queriesServiceMock.Setup(s => s.ValidateQuery(It.IsAny<WorkItemFilter>(), It.IsAny<WorkItemSort?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());

        _sut = new SavedQueriesService(_savedQueryRepoMock.Object, _projectRepoMock.Object, _queriesServiceMock.Object, new ProjectAccess(new Mock<IProjectMemberRepo>().Object));
    }

    private static SavedQueryEntity CreateEntity(Guid ownerId)
        => new()
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Name = "Mine",
            IsShared = false,
            Definition = SavedQueryMapper.SerializeDefinition(new WorkItemFilter(), null),
        };

    [Fact]
    public async Task UpdateSavedQuery_UpdateFailsAfterSuccessfulPrecheck_ReturnsSavedQueryNotFoundError()
    {
        var ownerId = Guid.NewGuid();
        var entity = CreateEntity(ownerId);
        _savedQueryRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _savedQueryRepoMock.Setup(r => r.Update(entity.Id, It.IsAny<Action<EntityUpdates<SavedQueryEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.UpdateSavedQuery(entity.Id, new Caller(ownerId, IsSiteAdmin: false), "Renamed", null, isShared: true, new WorkItemFilter(), null, CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<SavedQueryNotFoundError>(result.Error);
    }

    [Fact]
    public async Task SoftDeleteSavedQuery_DeleteFailsAfterSuccessfulPrecheck_Succeeds()
    {
        var ownerId = Guid.NewGuid();
        var entity = CreateEntity(ownerId);
        _savedQueryRepoMock.Setup(r => r.GetById(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _savedQueryRepoMock.Setup(r => r.SoftDelete(entity.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new DeleteOperationFailedError()));

        var result = await _sut.SoftDeleteSavedQuery(entity.Id, new Caller(ownerId, IsSiteAdmin: false), CancellationToken.None);

        Assert.False(result.HasError);
    }
}
