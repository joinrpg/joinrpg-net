using JoinRpg.Portal.Infrastructure.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace JoinRpg.Portal.Test.Identity;

public class RegisterReturnUrlTest
{
    [Fact]
    public void OrdinaryPage_ReturnsItsAddress()
        => RegisterReturnUrl.Get(CreateContext("Game", "/game/1", "?x=1")).ShouldBe("/game/1?x=1");

    [Fact]
    public void AccountPage_ReturnsReturnUrlFromQuery()
        => RegisterReturnUrl.Get(CreateContext("Account", "/Account/Login", "?ReturnUrl=%2Fgame%2F1")).ShouldBe("/game/1");

    [Fact]
    public void AccountPage_WithoutReturnUrl_ReturnsNull()
        => RegisterReturnUrl.Get(CreateContext("Account", "/Account/Login", "")).ShouldBeNull();

    [Fact]
    public void StatusCodePage_ReturnsNull()
    {
        var context = CreateContext(controller: null, "/error/404", "");
        context.Features.Set<IStatusCodeReExecuteFeature>(new StatusCodeReExecuteFeature { OriginalPath = "/no-such-page" });

        RegisterReturnUrl.Get(context).ShouldBeNull();
    }

    [Fact]
    public void ExceptionPage_ReturnsNull()
    {
        var context = CreateContext(controller: null, "/error", "");
        context.Features.Set<IExceptionHandlerPathFeature>(new ExceptionHandlerFeature { Path = "/game/1", Error = new InvalidOperationException() });

        RegisterReturnUrl.Get(context).ShouldBeNull();
    }

    private static DefaultHttpContext CreateContext(string? controller, string path, string query)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);
        context.Request.RouteValues["controller"] = controller;
        return context;
    }
}
