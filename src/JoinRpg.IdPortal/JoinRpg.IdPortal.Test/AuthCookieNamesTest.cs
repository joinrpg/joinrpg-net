using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.Test;

public class AuthCookieNamesTest
{
    // Имена по умолчанию из ASP.NET Core Identity: под ними cookie лежат у пользователей на проде и их же использует Portal.
    private const string DefaultApplicationCookie = ".AspNetCore.Identity.Application";
    private const string DefaultExternalCookie = "Identity.External";

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void OutsideDevelopment_NamesAreUnchanged_SoNobodyIsLoggedOut(string environment)
    {
        var (application, external) = GetCookieNames(environment);

        application.ShouldBe(DefaultApplicationCookie);
        external.ShouldBe(DefaultExternalCookie);
    }

    [Fact]
    public void InDevelopment_NamesDifferFromPortal()
    {
        var (application, external) = GetCookieNames("Development");

        application.ShouldNotBe(DefaultApplicationCookie);
        external.ShouldNotBe(DefaultExternalCookie);
        application.ShouldNotBe(external);
    }

    private static (string? Application, string? External) GetCookieNames(string environment)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        _ = builder.ConfigureServices();
        using var provider = builder.Services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>();
        return (options.Get(IdentityConstants.ApplicationScheme).Cookie.Name, options.Get(IdentityConstants.ExternalScheme).Cookie.Name);
    }
}
