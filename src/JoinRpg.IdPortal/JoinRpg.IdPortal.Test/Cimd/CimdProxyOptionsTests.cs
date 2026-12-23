using System.Net;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.Test.Cimd;

public class CimdProxyOptionsTests
{
    [Fact]
    public void WithoutSections_IsNotConfigured() => Bind([]).IsConfigured.ShouldBeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WithoutOutboundProxyAddress_UsesTelegramProxy(string? outboundAddress)
    {
        var options = Bind(new()
        {
            ["OutboundProxy:Address"] = outboundAddress,
            ["Telegram:Proxy:Address"] = "http://old.example.com:8080",
            ["Telegram:Proxy:Username"] = "old-user",
            ["Telegram:Proxy:Password"] = "old-password",
        });

        options.Address.ShouldBe("http://old.example.com:8080");
        options.Username.ShouldBe("old-user");
        options.Password.ShouldBe("old-password");
    }

    [Fact]
    public void WithOnlyOutboundProxy_UsesIt()
    {
        var options = Bind(new()
        {
            ["OutboundProxy:Address"] = "socks5://new.example.com:1080",
            ["OutboundProxy:Username"] = "new-user",
            ["OutboundProxy:Password"] = "new-password",
        });

        options.Address.ShouldBe("socks5://new.example.com:1080");
        options.Username.ShouldBe("new-user");
        options.Password.ShouldBe("new-password");
    }

    [Fact]
    public void WithBothProxies_TakesOutboundProxyWithoutOldCredentials()
    {
        var options = Bind(new()
        {
            ["OutboundProxy:Address"] = "socks5://new.example.com:1080",
            ["Telegram:Proxy:Address"] = "http://old.example.com:8080",
            ["Telegram:Proxy:Username"] = "old-user",
            ["Telegram:Proxy:Password"] = "old-password",
        });

        options.Address.ShouldBe("socks5://new.example.com:1080");
        options.Username.ShouldBeNull();
        options.Password.ShouldBeNull();
    }

    [Theory]
    [InlineData("not a uri")]
    [InlineData("proxy.example.com:8080")]
    [InlineData("ftp://proxy.example.com")]
    [InlineData("socks5://proxy.example.com")]
    public void InvalidAddress_IsRejected(string address) =>
        new CimdProxyOptions { Address = address }.TryGetUri(out _).ShouldBeFalse();

    [Theory]
    [InlineData("http://proxy.example.com:8080")]
    [InlineData("https://proxy.example.com:8443")]
    [InlineData("socks4://proxy.example.com:1080")]
    [InlineData("socks5://proxy.example.com:1080")]
    public void ValidAddress_IsAccepted(string address)
    {
        new CimdProxyOptions { Address = address }.TryGetUri(out var uri).ShouldBeTrue();
        uri.ShouldBe(new Uri(address));
    }

    [Fact]
    public void CredentialsInsideAddress_AreDropped()
    {
        // Этот URI попадает в лог.
        new CimdProxyOptions { Address = "http://user:secret@proxy.example.com:8080" }
            .TryGetUri(out var uri).ShouldBeTrue();

        uri!.ToString().ShouldNotContain("secret");
    }

    [Fact]
    public void Handler_UsesProxyWithCredentials()
    {
        using var handler = CimdMetadataLoader.CreateHandler(new CimdProxyOptions
        {
            Address = "http://proxy.example.com:8080",
            Username = "proxy-user",
            Password = "proxy-password",
        });

        var sockets = handler.ShouldBeOfType<SocketsHttpHandler>();
        sockets.UseProxy.ShouldBeTrue();
        var proxy = sockets.Proxy.ShouldBeOfType<WebProxy>();
        proxy.Address.ShouldBe(new Uri("http://proxy.example.com:8080"));
        var credentials = proxy.Credentials.ShouldBeOfType<NetworkCredential>();
        credentials.UserName.ShouldBe("proxy-user");
        credentials.Password.ShouldBe("proxy-password");
    }

    private static CimdProxyOptions Bind(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddCimdSupport(configuration)
            .BuildServiceProvider();

        // Заодно проверяем, что загрузчик собирается из зарегистрированного.
        _ = provider.GetRequiredService<ICimdMetadataLoader>();
        return provider.GetRequiredService<IOptions<CimdProxyOptions>>().Value;
    }
}
