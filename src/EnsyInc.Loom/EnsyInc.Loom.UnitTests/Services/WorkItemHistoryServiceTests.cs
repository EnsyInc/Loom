using System.Linq.Expressions;

using EnsyInc.Loom.Core.Models;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Models;
using EnsyInc.Loom.Services.Implementations;

using EnsyNet.Core.Results;

using Moq;

namespace EnsyInc.Loom.UnitTests.Services;

// Only covers what ServiceTests (black-box, against a real running instance) can't reach: a parent change referring
// to an item in a project the caller can't see. The API only lets an item's parent be in its own project, so such a
// change can't be made through it (it would take a parent moved or a rule relaxed later).
public sealed class WorkItemHistoryServiceTests
{
    private readonly Mock<IWorkItemRevisionRepo> _revisionRepoMock = new();
    private readonly Mock<IWorkItemRevisionChangeRepo> _changeRepoMock = new();
    private readonly Mock<IWorkItemRepo> _workItemRepoMock = new();
    private readonly Mock<IProjectMemberRepo> _memberRepoMock = new();
    private readonly WorkItemHistoryService _sut;

    public WorkItemHistoryServiceTests()
    {
        _sut = new WorkItemHistoryService(_revisionRepoMock.Object, _changeRepoMock.Object, _workItemRepoMock.Object, new ProjectAccess(_memberRepoMock.Object));
    }

    [Fact]
    public async Task GetHistory_ParentChangeToItemInProjectNotVisible_KeepsChangeWithThatSideRedacted()
    {
        var caller = new Caller(Guid.NewGuid(), IsSiteAdmin: false);
        var projectId = Guid.NewGuid();
        var hiddenProjectId = Guid.NewGuid();
        var itemId = Guid.NewGuid();
        var visibleParentId = Guid.NewGuid();
        var hiddenParentId = Guid.NewGuid();
        var revision = new WorkItemRevisionEntity { Id = Guid.NewGuid(), WorkItemId = itemId, ChangedById = caller.UserId, Kind = WorkItemRevisionKind.Updated };
        var change = new WorkItemRevisionChangeEntity
        {
            Id = Guid.NewGuid(),
            RevisionId = revision.Id,
            Property = WorkItemRevisionProperty.Parent,
            OldRefId = visibleParentId,
            OldValue = "PRJ-1",
            NewRefId = hiddenParentId,
            NewValue = "HID-1",
        };

        _workItemRepoMock.Setup(r => r.GetProjectIdIncludingDeleted(itemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<Guid?>(projectId));
        _workItemRepoMock.Setup(r => r.GetProjectIdsIncludingDeleted(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyDictionary<Guid, Guid>>(new Dictionary<Guid, Guid> { [visibleParentId] = projectId, [hiddenParentId] = hiddenProjectId }));
        var membership = new ProjectMemberEntity { Id = Guid.NewGuid(), ProjectId = projectId, UserId = caller.UserId, Role = ProjectRole.Viewer };
        _memberRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(membership));
        _memberRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<ProjectMemberEntity>>([membership]));
        _revisionRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemRevisionEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<WorkItemRevisionEntity>>([revision]));
        _changeRepoMock.Setup(r => r.GetManyByExpression(It.IsAny<Expression<Func<WorkItemRevisionChangeEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IEnumerable<WorkItemRevisionChangeEntity>>([change]));

        var result = await _sut.GetHistory(caller, itemId, CancellationToken.None);

        Assert.False(result.HasError);
        var redacted = Assert.Single(Assert.Single(result.Data!).Changes);
        Assert.Equal(WorkItemRevisionProperty.Parent, redacted.Property);
        Assert.Equal(visibleParentId, redacted.OldRefId);
        Assert.Equal("PRJ-1", redacted.OldValue);
        Assert.Null(redacted.NewRefId);
        Assert.Null(redacted.NewValue);
    }
}
