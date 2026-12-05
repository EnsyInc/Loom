using System.Net;
using System.Net.Http.Json;
using System.Text;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.ProjectMembers;

/// <summary><c>PUT /projects/{projectId}/members/{userId}</c>.</summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class SetProjectMemberTests(ApiFixture fixture) : ProjectMembersApiTestBase(fixture)
{
    [Fact]
    public async Task SetMember_ProjectAdminAddsUser_Returns200AndUserIsListed()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var user = await CreateUser(ct, "New", "Member");
        var project = await CreateProjectAs(admin.Token, ct);

        var response = await PutMember(project.Id, user.Id, ProjectRole.Contributor, admin.Token, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<GetProjectMemberResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(user.Id, body.UserId);
        Assert.Equal("New", body.FirstName);
        Assert.Equal(ProjectRole.Contributor, body.Role);
        Assert.Contains(await GetMembers(project.Id, ct), m => m.UserId == user.Id && m.Role == ProjectRole.Contributor);
    }

    [Fact]
    public async Task SetMember_ExistingMember_ChangesTheirRole()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, user.Id, ProjectRole.Viewer, ct, admin.Token);

        var response = await PutMember(project.Id, user.Id, ProjectRole.Admin, admin.Token, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var member = Assert.Single(await GetMembers(project.Id, ct), m => m.UserId == user.Id);
        Assert.Equal(ProjectRole.Admin, member.Role);
    }

    [Fact]
    public async Task SetMember_SiteAdminNotAMember_CanAddMembers()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);

        var response = await PutMember(project.Id, user.Id, ProjectRole.Viewer, null, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(ProjectRole.Viewer)]
    [InlineData(ProjectRole.Contributor)]
    public async Task SetMember_BelowAdmin_Returns403AndNothingChanges(ProjectRole callerRole)
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var caller = await CreateUser(ct);
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, caller.Id, callerRole, ct, admin.Token);

        var addOther = await PutMember(project.Id, user.Id, ProjectRole.Viewer, caller.Token, ct);
        var promoteSelf = await PutMember(project.Id, caller.Id, ProjectRole.Admin, caller.Token, ct);

        await AssertError(addOther, HttpStatusCode.Forbidden, "Forbidden", ct);
        await AssertError(promoteSelf, HttpStatusCode.Forbidden, "Forbidden", ct);
        var members = await GetMembers(project.Id, ct);
        Assert.DoesNotContain(members, m => m.UserId == user.Id);
        Assert.Equal(callerRole, Assert.Single(members, m => m.UserId == caller.Id).Role);
    }

    [Fact]
    public async Task SetMember_NonMember_ReturnsProjectNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var outsider = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);

        var response = await PutMember(project.Id, outsider.Id, ProjectRole.Admin, outsider.Token, ct);

        await AssertError(response, HttpStatusCode.NotFound, "ProjectNotFound", ct);
        Assert.DoesNotContain(await GetMembers(project.Id, ct), m => m.UserId == outsider.Id);
    }

    [Fact]
    public async Task SetMember_UnknownProject_ReturnsProjectNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = await CreateUser(ct);

        var response = await PutMember(Guid.NewGuid(), user.Id, ProjectRole.Viewer, null, ct);

        await AssertError(response, HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }

    [Fact]
    public async Task SetMember_UnknownOrDeletedUser_ReturnsReferencedUserNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var deleted = await CreateUser(ct);
        (await Send(HttpMethod.Delete, "/users/me", null, deleted.Token, ct)).EnsureSuccessStatusCode();
        var project = await CreateProjectAs(null, ct);

        await AssertError(await PutMember(project.Id, Guid.NewGuid(), ProjectRole.Viewer, null, ct), HttpStatusCode.NotFound, "ReferencedUserNotFound", ct);
        await AssertError(await PutMember(project.Id, deleted.Id, ProjectRole.Viewer, null, ct), HttpStatusCode.NotFound, "ReferencedUserNotFound", ct);
    }

    [Fact]
    public async Task SetMember_DemotingTheLastAdmin_Returns409()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);

        var bySelf = await PutMember(project.Id, admin.Id, ProjectRole.Contributor, admin.Token, ct);
        var bySiteAdmin = await PutMember(project.Id, admin.Id, ProjectRole.Viewer, null, ct);

        await AssertError(bySelf, HttpStatusCode.Conflict, "LastProjectAdmin", ct);
        await AssertError(bySiteAdmin, HttpStatusCode.Conflict, "LastProjectAdmin", ct);
        Assert.Equal(ProjectRole.Admin, Assert.Single(await GetMembers(project.Id, ct)).Role);
    }

    [Fact]
    public async Task SetMember_LastTwoAdminsDemotedConcurrently_OneAdminRemains()
    {
        var ct = TestContext.Current.CancellationToken;

        // A race may not happen on any one try, so try a few times; no try may leave the project without an Admin.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var first = await CreateUser(ct);
            var second = await CreateUser(ct);
            var project = await CreateProjectAs(first.Token, ct);
            await AddMember(project.Id, second.Id, ProjectRole.Admin, ct, first.Token);

            var responses = await Task.WhenAll(
                PutMember(project.Id, first.Id, ProjectRole.Viewer, first.Token, ct),
                PutMember(project.Id, second.Id, ProjectRole.Viewer, second.Token, ct));

            Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
            Assert.Single(await GetMembers(project.Id, ct), m => m.Role == ProjectRole.Admin);
        }
    }

    [Fact]
    public async Task SetMember_DemotingAnAdminWhenAnotherRemains_Returns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var other = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, other.Id, ProjectRole.Admin, ct, admin.Token);

        var response = await PutMember(project.Id, admin.Id, ProjectRole.Viewer, admin.Token, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ProjectRole.Viewer, Assert.Single(await GetMembers(project.Id, ct), m => m.UserId == admin.Id).Role);
    }

    [Fact]
    public async Task SetMember_UnknownRole_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = await CreateUser(ct);
        var project = await CreateProjectAs(null, ct);
        using var content = new StringContent("""{"role":"Owner"}""", Encoding.UTF8, "application/json");

        var response = await Fixture.Client.PutAsync($"/projects/{project.Id}/members/{user.Id}", content, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SetMember_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Put, $"/projects/{Guid.NewGuid()}/members/{Guid.NewGuid()}", ct);
    }
}
