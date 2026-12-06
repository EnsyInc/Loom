using System.Net;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.ProjectMembers;

/// <summary>
/// Deleting a user (themselves, or by a site admin) deletes their project memberships. Seen through the last-Admin
/// guard: once the other Admin's user is deleted, the remaining Admin is the last one and can no longer step down.
/// </summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class ProjectMembershipCascadeTests(ApiFixture fixture) : ProjectMembersApiTestBase(fixture)
{
    [Fact]
    public async Task DeleteMe_DeletesTheirMemberships()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, admin, other) = await CreateProjectWithTwoAdmins(ct);

        (await Send(HttpMethod.Delete, "/users/me", null, other.Token, ct)).EnsureSuccessStatusCode();

        await AssertMembershipGone(project.Id, admin, other, ct);
    }

    [Fact]
    public async Task DeleteUserById_DeletesTheirMemberships()
    {
        var ct = TestContext.Current.CancellationToken;
        var (project, admin, other) = await CreateProjectWithTwoAdmins(ct);

        (await Fixture.Client.DeleteAsync($"/users/{other.Id}", ct)).EnsureSuccessStatusCode();

        await AssertMembershipGone(project.Id, admin, other, ct);
    }

    private async Task<(GetProjectResponse Project, TestUser Admin, TestUser Other)> CreateProjectWithTwoAdmins(CancellationToken ct)
    {
        var admin = await CreateUser(ct);
        var other = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, other.Id, ProjectRole.Admin, ct, admin.Token);
        return (project, admin, other);
    }

    private async Task AssertMembershipGone(Guid projectId, TestUser admin, TestUser deleted, CancellationToken ct)
    {
        Assert.Equal(admin.Id, Assert.Single(await GetMembers(projectId, ct)).UserId);
        var stepDown = await PutMember(projectId, admin.Id, ProjectRole.Viewer, admin.Token, ct);
        await AssertError(stepDown, HttpStatusCode.Conflict, "LastProjectAdmin", ct);

        // Signing in again is a new account, which isn't a member.
        await AssertError(await Send(HttpMethod.Get, $"/projects/{projectId}/members", null, deleted.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }
}
