using System.Net;

namespace JoinRpg.Portal.Test.Infrastructure.DiscoverFilters;

/// <summary>
/// #6480: мусор вместо {projectId} в маршруте (сканеры SQL-инъекций) должен давать 404, а не 500.
/// Разбор значения маршрута — в <see cref="ProjectIdExtractorTest"/>.
/// </summary>
public class InvalidRouteProjectIdTests(IntegrationTestPortalFactory factory)
    : IClassFixture<IntegrationTestPortalFactory>
{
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
}
