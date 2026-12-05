using System.Net;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.ProjectMembers;

/// <summary><c>DELETE /projects/{projectId}/members/{userId}</c>.</summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class RemoveProjectMemberTests(ApiFixture fixture) : ProjectMembersApiTestBase(fixture)
{
    [Fact]
    public async Task RemoveMember_ProjectAdmin_Returns204AndUserLosesAccess()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, user.Id, ProjectRole.Contributor, ct, admin.Token);

        var response = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{user.Id}", null, admin.Token, ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await GetMembers(project.Id, ct), m => m.UserId == user.Id);
        await AssertError(await Send(HttpMethod.Get, $"/projects/{project.Id}/members", null, user.Token, ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }

    [Theory]
    [InlineData(ProjectRole.Viewer)]
    [InlineData(ProjectRole.Contributor)]
    public async Task RemoveMember_MemberRemovesThemselves_Returns204(ProjectRole role)
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, user.Id, role, ct, admin.Token);

        var response = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{user.Id}", null, user.Token, ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(await GetMembers(project.Id, ct), m => m.UserId == user.Id);
    }

    [Theory]
    [InlineData(ProjectRole.Viewer)]
    [InlineData(ProjectRole.Contributor)]
    public async Task RemoveMember_BelowAdminRemovingSomeoneElse_Returns403(ProjectRole callerRole)
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var caller = await CreateUser(ct);
        var other = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, caller.Id, callerRole, ct, admin.Token);
        await AddMember(project.Id, other.Id, ProjectRole.Viewer, ct, admin.Token);

        var response = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{other.Id}", null, caller.Token, ct);

        await AssertError(response, HttpStatusCode.Forbidden, "Forbidden", ct);
        Assert.Contains(await GetMembers(project.Id, ct), m => m.UserId == other.Id);
    }

    [Fact]
    public async Task RemoveMember_NonMember_Returns204AndLeavesMembersAsTheyAre()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var outsider = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);

        // To someone who can't see the project it doesn't exist, and removing from what doesn't exist does nothing.
        var removeAdmin = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{admin.Id}", null, outsider.Token, ct);
        var removeSelf = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{outsider.Id}", null, outsider.Token, ct);

        Assert.Equal(HttpStatusCode.NoContent, removeAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, removeSelf.StatusCode);
        Assert.Contains(await GetMembers(project.Id, ct), m => m.UserId == admin.Id && m.Role == ProjectRole.Admin);
    }

    [Fact]
    public async Task RemoveMember_UnknownProject_Returns204()
    {
        var ct = TestContext.Current.CancellationToken;

        var response = await Fixture.Client.DeleteAsync($"/projects/{Guid.NewGuid()}/members/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task RemoveMember_NotAMemberOrRemovedTwice_Returns204()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, user.Id, ProjectRole.Viewer, ct, admin.Token);

        var first = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{user.Id}", null, admin.Token, ct);
        var second = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{user.Id}", null, admin.Token, ct);
        var unknown = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{Guid.NewGuid()}", null, admin.Token, ct);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
    }

    [Fact]
    public async Task RemoveMember_LastAdmin_Returns409()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var viewer = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, viewer.Id, ProjectRole.Viewer, ct, admin.Token);

        var bySelf = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{admin.Id}", null, admin.Token, ct);
        var bySiteAdmin = await Fixture.Client.DeleteAsync($"/projects/{project.Id}/members/{admin.Id}", ct);

        await AssertError(bySelf, HttpStatusCode.Conflict, "LastProjectAdmin", ct);
        await AssertError(bySiteAdmin, HttpStatusCode.Conflict, "LastProjectAdmin", ct);
        Assert.Contains(await GetMembers(project.Id, ct), m => m.UserId == admin.Id && m.Role == ProjectRole.Admin);
    }

    [Fact]
    public async Task RemoveMember_AdminWhenAnotherRemains_Returns204()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var other = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, other.Id, ProjectRole.Admin, ct, admin.Token);

        var response = await Send(HttpMethod.Delete, $"/projects/{project.Id}/members/{admin.Id}", null, admin.Token, ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(other.Id, Assert.Single(await GetMembers(project.Id, ct)).UserId);
    }

    [Fact]
    public async Task RemoveMember_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Delete, $"/projects/{Guid.NewGuid()}/members/{Guid.NewGuid()}", ct);
    }
}
