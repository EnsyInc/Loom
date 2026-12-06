using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.ProjectMembers;

/// <summary><c>GET /projects/{projectId}/members</c>.</summary>
[Collection(ApiCollectionDefinition.Name)]
public sealed class GetProjectMembersTests(ApiFixture fixture) : ProjectMembersApiTestBase(fixture)
{
    [Fact]
    public async Task GetMembers_CreatorIsTheOnlyMemberAsAdmin()
    {
        var ct = TestContext.Current.CancellationToken;
        var creator = await CreateUser(ct);
        var project = await CreateProjectAs(creator.Token, ct);

        var members = await GetMembers(project.Id, ct);

        var member = Assert.Single(members);
        Assert.Equal(creator.Id, member.UserId);
        Assert.Equal(ProjectRole.Admin, member.Role);
    }

    [Fact]
    public async Task GetMembers_AsViewer_ReturnsMembersWithRolesOrderedByName()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct, "Zoe", "Admin");
        var viewer = await CreateUser(ct, "Adam", "Viewer");
        var contributor = await CreateUser(ct, "Mia", "Contributor");
        var project = await CreateProjectAs(admin.Token, ct);
        await AddMember(project.Id, viewer.Id, ProjectRole.Viewer, ct, admin.Token);
        await AddMember(project.Id, contributor.Id, ProjectRole.Contributor, ct, admin.Token);

        var response = await Send(HttpMethod.Get, $"/projects/{project.Id}/members", null, viewer.Token, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<GetProjectMembersResponse>(ApiFixture.JsonOptions, ct))!;
        Assert.Equal(
            [(viewer.Id, ProjectRole.Viewer), (contributor.Id, ProjectRole.Contributor), (admin.Id, ProjectRole.Admin)],
            body.Members.Select(m => (m.UserId, m.Role)));
        var adam = body.Members.First();
        Assert.Equal("Adam", adam.FirstName);
        Assert.Equal("Viewer", adam.LastName);
    }

    [Fact]
    public async Task GetMembers_NonMember_ReturnsProjectNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var outsider = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);

        var response = await Send(HttpMethod.Get, $"/projects/{project.Id}/members", null, outsider.Token, ct);

        await AssertError(response, HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }

    [Fact]
    public async Task GetMembers_SiteAdminNotAMember_ReturnsMembers()
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await CreateUser(ct);
        var project = await CreateProjectAs(admin.Token, ct);

        var response = await Fixture.Client.GetAsync($"/projects/{project.Id}/members", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetMembers_UnknownOrDeletedProject_ReturnsProjectNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var project = await CreateProjectAs(null, ct);
        (await Fixture.Client.DeleteAsync($"/projects/{project.Id}", ct)).EnsureSuccessStatusCode();

        await AssertError(await Fixture.Client.GetAsync($"/projects/{project.Id}/members", ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
        await AssertError(await Fixture.Client.GetAsync($"/projects/{Guid.NewGuid()}/members", ct), HttpStatusCode.NotFound, "ProjectNotFound", ct);
    }

    [Fact]
    public async Task GetMembers_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Get, $"/projects/{Guid.NewGuid()}/members", ct);
    }
}
