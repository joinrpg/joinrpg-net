using System.Net;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using Microsoft.AspNetCore.Http;

namespace JoinRpg.Portal.Test.Infrastructure.DiscoverFilters;

/// <summary>
/// #6480: мусор вместо {projectId} в маршруте (сканеры SQL-инъекций) должен давать 404, а не 500.
/// </summary>
public class InvalidRouteProjectIdTests(IntegrationTestPortalFactory factory)
    : IClassFixture<IntegrationTestPortalFactory>
{
    [Theory]
    [InlineData("projectId", "20004 ORDER BY 1-- -")]
    [InlineData("ProjectId", "20004' AND EXTRACTVALUE(1)")]
    [InlineData("PROJECTID", "abc")]
    public void GarbageRouteProjectIdIsInvalid(string key, string value)
        => CreateRequest(key, value).HasInvalidRouteProjectId().ShouldBeTrue();

    [Theory]
    [InlineData("projectId", "123")]
    [InlineData("projectId", "Project(123)")]
    [InlineData("projectId", "")]
    [InlineData("characterId", "abc")]
    public void ParsableOrMissingRouteProjectIdIsNotInvalid(string key, string value)
        => CreateRequest(key, value).HasInvalidRouteProjectId().ShouldBeFalse();

    [Fact]
    public void NoRouteValuesIsNotInvalid()
        => new DefaultHttpContext().Request.HasInvalidRouteProjectId().ShouldBeFalse();

    [Theory]
    [InlineData("/20004%20ORDER%20BY%201--%20-/home")]
    [InlineData("/20004%20ORDER%20BY%201--%20-/masters")]
    public async Task GarbageProjectIdInUrlIsNotFound(string path)
    {
        var client = factory.CreateClientWithoutRedirects();

        var response = await client.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GarbageProjectIdInApiUrlIsNotFoundProblemDetails()
    {
        var client = factory.CreateClientWithoutRedirects();

        var response = await client.GetAsync("/x-game-api/abc/metadata/fields");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    private static HttpRequest CreateRequest(string key, string value)
    {
        var context = new DefaultHttpContext();
        context.Request.RouteValues[key] = value;
        return context.Request;
    }
}
