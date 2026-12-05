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

// Only covers scenarios ServiceTests (black-box, against a real running instance) can't reach:
// UpsertOnLogin's insert racing with a concurrent first login for the same entraObjectId, the
// update failing after a successful existence pre-check (the row vanishes in between), it skipping the
// update when the profile is unchanged (only visible via Verify), and
// SoftDeleteUser racing with a concurrent delete or failing partway (so the transaction rolls back), and
// SearchUsers' repo failure and the result cap (50) it asks the repo for.
public sealed class UsersServiceTests
{
    private readonly Mock<IUserRepo> _userRepoMock = new();
    private readonly Mock<ISavedQueryRepo> _savedQueryRepoMock = new();
    private readonly Mock<IProjectMemberRepo> _memberRepoMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly UsersService _sut;

    private bool _inTransaction;

    public UsersServiceTests()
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

        _sut = new UsersService(_userRepoMock.Object, _savedQueryRepoMock.Object, _memberRepoMock.Object, _unitOfWorkMock.Object);
    }

    private static UserEntity CreateEntity(Guid? id = null, string entraObjectId = "entra-object-id")
        => new()
        {
            Id = id ?? Guid.NewGuid(),
            EntraObjectId = entraObjectId,
            FirstName = "First",
            LastName = "Last",
            Email = "user@example.com",
        };

    [Fact]
    public async Task UpsertOnLogin_InsertRacesWithConcurrentFirstLogin_ReturnsWinnersUser()
    {
        var entraObjectId = "entra-object-id";
        var winner = CreateEntity(entraObjectId: entraObjectId);

        _userRepoMock.SetupSequence(r => r.GetByExpression(It.IsAny<Expression<Func<UserEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<UserEntity>(new EntityNotFoundError<UserEntity>()))
            .ReturnsAsync(Result.Ok(winner));
        _userRepoMock.Setup(r => r.Insert(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<UserEntity>(new UniqueConstraintViolationError(new InvalidOperationException())));

        var result = await _sut.UpsertOnLogin(entraObjectId, "First", "Last", "user@example.com", CancellationToken.None);

        Assert.False(result.HasError);
        Assert.Equal(winner.Id, result.Data.Id);
    }

    [Fact]
    public async Task UpsertOnLogin_UpdateFailsAfterSuccessfulGet_ReturnsUserNotFoundError()
    {
        var entity = CreateEntity();
        var user = entity.ToCoreModel();
        _userRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<UserEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));
        _userRepoMock.Setup(r => r.Update(user.Id, It.IsAny<Action<EntityUpdates<UserEntity>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new UpdateOperationFailedError()));

        var result = await _sut.UpsertOnLogin(user.EntraObjectId, "New First", "New Last", "new@example.com", CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UserNotFoundError>(result.Error);
    }

    [Fact]
    public async Task UpsertOnLogin_ProfileUnchanged_ReturnsUserWithoutUpdating()
    {
        var entity = CreateEntity();
        _userRepoMock.Setup(r => r.GetByExpression(It.IsAny<Expression<Func<UserEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok(entity));

        var result = await _sut.UpsertOnLogin(entity.EntraObjectId, entity.FirstName, entity.LastName, entity.Email, CancellationToken.None);

        Assert.False(result.HasError);
        Assert.Equal(entity.Id, result.Data.Id);
        _userRepoMock.Verify(r => r.Update(It.IsAny<Guid>(), It.IsAny<Action<EntityUpdates<UserEntity>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SoftDeleteUser_SavedQueriesDeleteFails_ReturnsUnexpectedErrorFromTransaction()
    {
        var id = Guid.NewGuid();
        _userRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Deleting the user must run inside the transaction.");
                return Result.Ok();
            });
        _savedQueryRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<SavedQueryEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Deleting the user's saved queries must run inside the user delete's transaction.");
                return Result.FromError<int>(new UnexpectedError());
            });

        var result = await _sut.SoftDeleteUser(id, CancellationToken.None);

        // Returned as an error from RunInTransaction, which rolls the user's delete back.
        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task SoftDeleteUser_MembershipsDeleteFails_ReturnsUnexpectedErrorFromTransaction()
    {
        var id = Guid.NewGuid();
        _userRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok());
        _savedQueryRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<SavedQueryEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<int>(new BulkDeleteOperationFailedError()));
        _memberRepoMock.Setup(r => r.SoftDelete(It.IsAny<Expression<Func<ProjectMemberEntity, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                Assert.True(_inTransaction, "Deleting the user's memberships must run inside the user delete's transaction.");
                return Result.FromError<int>(new UnexpectedError());
            });

        var result = await _sut.SoftDeleteUser(id, CancellationToken.None);

        // Returned as an error from RunInTransaction, which rolls the user's delete back.
        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Fact]
    public async Task SoftDeleteUser_UserAlreadyDeletedConcurrently_ReturnsOk()
    {
        var id = Guid.NewGuid();
        _userRepoMock.Setup(r => r.SoftDelete(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError(new DeleteOperationFailedError()));

        var result = await _sut.SoftDeleteUser(id, CancellationToken.None);

        Assert.False(result.HasError);
        _savedQueryRepoMock.Verify(r => r.SoftDelete(It.IsAny<Expression<Func<SavedQueryEntity, bool>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SearchUsers_RepoFails_ReturnsUnexpectedError()
    {
        _userRepoMock.Setup(r => r.Search(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.FromError<IReadOnlyList<UserEntity>>(new UnexpectedError()));

        var result = await _sut.SearchUsers("anyone", CancellationToken.None);

        Assert.True(result.HasError);
        Assert.IsType<UnexpectedError>(result.Error);
    }

    [Theory]
    [InlineData("  ada  ", "ada")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public async Task SearchUsers_PassesTrimmedTermAndResultCapToRepo(string? search, string? expectedTerm)
    {
        _userRepoMock.Setup(r => r.Search(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Ok<IReadOnlyList<UserEntity>>([CreateEntity()]));

        var result = await _sut.SearchUsers(search, CancellationToken.None);

        Assert.False(result.HasError);
        _userRepoMock.Verify(r => r.Search(expectedTerm, 50, It.IsAny<CancellationToken>()), Times.Once);
    }
}
