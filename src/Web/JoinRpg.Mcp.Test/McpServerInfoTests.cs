using JoinRpg.Common.WebInfrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>
/// <c>serverInfo</c> должен укладываться в ограничения MCP Server Card (SEP-2127): карточка (#6730)
/// возьмёт данные отсюда, а клиенты сверяют её с <c>serverInfo</c>.
/// </summary>
public class McpServerInfoTests
{
    private static readonly JoinRpgHostNamesOptions HostNames = new()
    {
        MainHost = "dev.joinrpg.ru",
        IdHost = "devid.joinrpg.ru",
        KogdaIgraHost = "dev.kogda-igra.ru",
        RatingHost = "rating.bastilia.ru",
    };

    [Fact]
    public void Name_IsValidForServerCard()
    {
        var name = GetServerInfo().Name;

        name.Length.ShouldBeInRange(3, 200);

        var parts = name.Split('/');
        parts.Length.ShouldBe(2);
        parts.ShouldAllBe(part => part.Length > 0);
        parts[0].ShouldAllBe(c => char.IsAsciiLetterOrDigit(c) || c == '.' || c == '-');
        parts[1].ShouldAllBe(c => char.IsAsciiLetterOrDigit(c) || c == '.' || c == '-' || c == '_');
    }

    [Fact]
    public void Texts_FitServerCardLimits()
    {
        var info = GetServerInfo();

        info.Title.ShouldNotBeNull().Length.ShouldBeInRange(1, 100);
        info.Description.ShouldNotBeNull().Length.ShouldBeInRange(1, 100);
    }

    [Fact]
    public void WebsiteUrl_PointsToConfiguredHost()
        => new Uri(GetServerInfo().WebsiteUrl.ShouldNotBeNull()).Host.ShouldBe(HostNames.MainHost);

    private static Implementation GetServerInfo()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddJoinMcp(
            new McpResourceOptions { ClientId = "portal-mcp", ClientSecret = "s3cret" },
            HostNames);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<McpServerOptions>>().Value.ServerInfo.ShouldNotBeNull();
    }
}
