using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;
using EnsyNet.DataAccess.Abstractions.Errors;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers a scenario ServiceTests (black-box, against a real running instance) can't reach:
// SoftDeleteLink's delete racing with a concurrent delete of the same link between the lookup and
// the delete itself, which must be treated as success (idempotent), not surfaced as an error.
public sealed class WorkItemLinksServiceTests
{
    private readonly Mock<IWorkItemRelRepo> _relRepoMock = new();
    private readonly Mock<IWorkItemRelTypeRepo> _relTypeRepoMock = new();
    private readonly Mock<IWorkItemRepo> _workItemRepoMock = new();
    private readonly WorkItemLinksService _sut;

    public WorkItemLinksServiceTests()
    {
        _sut = new WorkItemLinksService(_relRepoMock.Object, _relTypeRepoMock.Object, _workItemRepoMock.Object);
    }

    [Fact]
    public async Task SoftDeleteLink_DeleteRacesWithConcurrentDelete_ReturnsOk()
    {
        var link = new WorkItemRelEntity { Id = Guid.NewGuid(), TypeId = Guid.NewGuid(), SourceId = Guid.NewGuid(), TargetId = Guid.NewGuid() };
        _relRepoMock.Setup(r => r.GetById(link.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(link));
        _relRepoMock.Setup(r => r.SoftDelete(link.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new DeleteOperationFailedError()));

        var result = await _sut.SoftDeleteLink(link.SourceId, link.Id, CancellationToken.None);

        Assert.False(result.HasError);
    }
}
