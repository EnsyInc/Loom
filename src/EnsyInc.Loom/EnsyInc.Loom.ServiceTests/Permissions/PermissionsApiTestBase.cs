using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;
using EnsyInc.Loom.ServiceTests.ProjectMembers;

namespace EnsyInc.Loom.ServiceTests.Permissions;

/// <summary>
/// Shared setup for the project permission tests: a ready project (with a type and a work item) created by the
/// default test user (a site admin), and one user per project role plus a user who isn't a member, none of them
/// site admins.
/// </summary>
public abstract class PermissionsApiTestBase(ApiFixture fixture) : ProjectMembersApiTestBase(fixture)
{
    /// <summary>A project with an item in it, and a user for each role (and one outside the project).</summary>
    protected sealed record Scenario(
        GetProjectResponse Project,
        GetWorkItemTypeResponse Type,
        GetStatusResponse ToDo,
        GetStatusResponse InProgress,
        GetWorkItemResponse Item,
        TestUser Viewer,
        TestUser Contributor,
        TestUser Admin,
        TestUser Outsider);

    protected async Task<Scenario> CreateScenario(CancellationToken ct)
    {
        var (project, type, toDo, inProgress) = await CreateReadyProjectAndType(ct);
        var item = await CreateWorkItem(project.Id, type.Id, $"Item-{Guid.NewGuid()}", ct: ct);

        var viewer = await CreateUser(ct, "Viewer");
        var contributor = await CreateUser(ct, "Contributor");
        var admin = await CreateUser(ct, "Admin");
        var outsider = await CreateUser(ct, "Outsider");
        await AddMember(project.Id, viewer.Id, ProjectRole.Viewer, ct);
        await AddMember(project.Id, contributor.Id, ProjectRole.Contributor, ct);
        await AddMember(project.Id, admin.Id, ProjectRole.Admin, ct);

        return new Scenario(project, type, toDo, inProgress, item, viewer, contributor, admin, outsider);
    }

    /// <summary>Creates a work item as the user <paramref name="token"/> belongs to; it is deleted on dispose by the test user.</summary>
    protected async Task<GetWorkItemResponse> CreateWorkItemAs(string token, Guid projectId, Guid typeId, CancellationToken ct, Guid? parentId = null)
    {
        var response = await Send(HttpMethod.Post, "/work-items", new CreateWorkItemRequest(projectId, typeId, $"Item-{Guid.NewGuid()}", null, null, parentId, null, null), token, ct);
        await AssertStatus(response, HttpStatusCode.Created, ct);
        var body = (await response.Content.ReadFromJsonAsync<GetWorkItemResponse>(ApiFixture.JsonOptions, ct))!;
        TrackCleanup(c => Fixture.Client.DeleteAsync($"/work-items/{body.Id}", c));
        return body;
    }

    protected static async Task AssertStatus(HttpResponseMessage response, HttpStatusCode status, CancellationToken ct)
        => Assert.True(response.StatusCode == status, $"Expected {(int)status}, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");

    protected static Task AssertForbidden(HttpResponseMessage response, CancellationToken ct)
        => AssertError(response, HttpStatusCode.Forbidden, "Forbidden", ct);

    protected static async Task<T> ReadAs<T>(HttpResponseMessage response, CancellationToken ct)
    {
        await AssertStatus(response, HttpStatusCode.OK, ct);
        return (await response.Content.ReadFromJsonAsync<T>(ApiFixture.JsonOptions, ct))!;
    }
}
