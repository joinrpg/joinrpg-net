using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using Microsoft.AspNetCore.Http;

namespace JoinRpg.Portal.Test.Infrastructure;

public class ProjectIdExtractorTest
{
    [Theory]
    [InlineData("projectId", "100")]
    [InlineData("ProjectId", "100")]
    [InlineData("PROJECTID", "Project(100)")]
    public void ShouldParseRouteValue(string key, string value)
    {
        CreateRequest(key, value).TryGetRouteProjectId(out var projectId).ShouldBeTrue();
        projectId.ShouldBe(new(100));
    }

    [Theory]
    [InlineData("20004 ORDER BY 1-- -")]
    [InlineData("20004' AND EXTRACTVALUE(1)")]
    [InlineData("x100")]
    [InlineData("0")]
    public void ShouldReportGarbageRouteValue(string value)
    {
        CreateRequest("projectId", value).TryGetRouteProjectId(out var projectId).ShouldBeTrue();
        projectId.ShouldBeNull();
    }

    [Theory]
    [InlineData("projectId", "")]
    [InlineData("characterId", "100")]
    public void ShouldIgnoreMissingRouteValue(string key, string value)
        => CreateRequest(key, value).TryGetRouteProjectId(out _).ShouldBeFalse();

    [Fact]
    public void ShouldIgnoreNoRouteValues()
        => new DefaultHttpContext().Request.TryGetRouteProjectId(out _).ShouldBeFalse();

    [Fact]
    public async Task MiddlewareShouldTakeProjectFromRoute()
    {
        var context = CreateRequest("projectId", "100").HttpContext;
        context.Request.QueryString = new QueryString("?projectId=200");

        var nextCalled = await InvokeMiddleware(context);

        nextCalled.ShouldBeTrue();
        context.TryGetProjectIdFromItems().ShouldBe(new(100));
    }

    [Fact]
    public async Task MiddlewareShouldFallBackToQuery()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?projectId=200");

        var nextCalled = await InvokeMiddleware(context);

        nextCalled.ShouldBeTrue();
        context.TryGetProjectIdFromItems().ShouldBe(new(200));
    }

    [Fact]
    public async Task MiddlewareShouldReturnNotFoundOnGarbageRouteValue()
    {
        var context = CreateRequest("projectId", "20004 ORDER BY 1-- -").HttpContext;
        context.Request.QueryString = new QueryString("?projectId=200");

        var nextCalled = await InvokeMiddleware(context);

        nextCalled.ShouldBeFalse();
        context.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        context.TryGetProjectIdFromItems().ShouldBeNull();
    }

    private static async Task<bool> InvokeMiddleware(HttpContext context)
    {
        var nextCalled = false;
        var middleware = new DiscoverProjectMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        await middleware.InvokeAsync(context);
        return nextCalled;
    }

    private static HttpRequest CreateRequest(string key, string value)
    {
        var context = new DefaultHttpContext();
        context.Request.RouteValues[key] = value;
        return context.Request;
    }
}
