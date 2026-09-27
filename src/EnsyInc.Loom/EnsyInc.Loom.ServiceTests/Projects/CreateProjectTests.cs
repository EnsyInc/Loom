using System.Net;
using System.Net.Http.Json;

using EnsyInc.Loom.ServiceTests.Auth;
using EnsyInc.Loom.ServiceTests.Fixtures;
using EnsyInc.Loom.ServiceTests.Models;

namespace EnsyInc.Loom.ServiceTests.Projects;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CreateProjectTests(ApiFixture fixture) : ProjectsApiTestBase(fixture)
{
    [Fact]
    public async Task CreateProject_ValidBody_ReturnsCreatedAndLocationRoundTrips()
    {
        var ct = TestContext.Current.CancellationToken;
        var name = $"Test-Project-{Guid.NewGuid()}";
        var key = NewKey();

        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest(name, key), ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<GetProjectResponse>(ApiFixture.JsonOptions, ct);
        Assert.NotNull(created);
        Assert.Equal(name, created!.Name);
        Assert.Equal(key, created.Key);
        Assert.NotEqual(Guid.Empty, created.Id);
        CreatedProjectIds.Add(created.Id);

        Assert.NotNull(response.Headers.Location);
        var getResponse = await Fixture.Client.GetAsync(response.Headers.Location, ct);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<GetProjectResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal(created.Id, fetched!.Id);
    }

    [Fact]
    public async Task CreateProject_EmptyName_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest(string.Empty, NewKey()), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Name", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateProject_NameLongerThanMaximum_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest(new string('a', 257), NewKey()), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
    }

    [Fact]
    public async Task CreateProject_EmptyKey_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest($"Test-Project-{Guid.NewGuid()}", string.Empty), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Key", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateProject_KeyLongerThanMaximum_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest($"Test-Project-{Guid.NewGuid()}", "ABCDEF"), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Key", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateProject_KeyWithLowercase_IsNormalizedToUppercase()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest($"Test-Project-{Guid.NewGuid()}", "abcde"), ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<GetProjectResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ABCDE", created!.Key);
        CreatedProjectIds.Add(created.Id);
    }

    [Fact]
    public async Task CreateProject_KeyWithInvalidCharacters_ReturnsBadRequestWithValidationError()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest($"Test-Project-{Guid.NewGuid()}", "AB-CD"), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ValidationError", error!.ErrorCode);
        Assert.Contains("Key", error.Parameters.Keys);
    }

    [Fact]
    public async Task CreateProject_KeyAlreadyExists_ReturnsConflict()
    {
        var ct = TestContext.Current.CancellationToken;
        var existing = await CreateProject($"Test-Project-{Guid.NewGuid()}", ct);

        var response = await Fixture.Client.PostAsJsonAsync("/projects", new CreateProjectRequest($"Test-Project-{Guid.NewGuid()}", existing.Key), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(ApiFixture.JsonOptions, ct);
        Assert.Equal("ProjectKeyAlreadyExists", error!.ErrorCode);
        Assert.Equal(existing.Id.ToString(), error.Parameters["ExistingProjectId"]);
    }

    [Fact]
    public async Task CreateProject_NoTokenOrBadToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        await AuthAssertions.AssertRequiresAuthentication(Fixture, HttpMethod.Post, "/projects", ct);
    }

    private static string NewKey() => Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
}
