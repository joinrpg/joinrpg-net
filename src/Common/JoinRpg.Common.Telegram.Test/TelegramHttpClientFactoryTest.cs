using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramHttpClientFactoryTest
{
    [Fact]
    public void Create_WithNullOptions_ReturnsNull()
    {
        var result = TelegramHttpClientFactory.Create(null);

        result.ShouldBeNull();
    }

    [Fact]
    public void Create_WithAddressOnly_ReturnsHttpClient()
    {
        var options = new TelegramProxyOptions { Address = "http://proxy.example.com:8080" };

        using var result = TelegramHttpClientFactory.Create(options);

        result.ShouldNotBeNull();
    }

    [Fact]
    public void CreateHandler_WithHttpAddressAndCredentials_ConfiguresPrimaryHandler()
    {
        var options = new TelegramProxyOptions
        {
            Address = "http://proxy.example.com:8080",
            Username = "proxy-user",
            Password = "proxy-password",
        };

        using var handler = TelegramHttpClientFactory.CreateHandler(options);

        handler.UseProxy.ShouldBeTrue();
        var proxy = handler.Proxy.ShouldBeOfType<WebProxy>();
        proxy.Address.ShouldBe(new Uri(options.Address));
        var credentials = proxy.Credentials.ShouldBeOfType<NetworkCredential>();
        credentials.UserName.ShouldBe("proxy-user");
        credentials.Password.ShouldBe("proxy-password");
    }

    [Fact]
    public void CreateHandler_WithSocks5Address_ConfiguresProxy()
    {
        var options = new TelegramProxyOptions { Address = "socks5://proxy.example.com:1080" };

        using var handler = TelegramHttpClientFactory.CreateHandler(options);

        handler.UseProxy.ShouldBeTrue();
        handler.Proxy.ShouldBeOfType<WebProxy>().Address.ShouldBe(new Uri(options.Address));
    }

    [Fact]
    public void CreateHandler_WithoutCredentials_DoesNotSetProxyCredentials()
    {
        var options = new TelegramProxyOptions { Address = "http://proxy.example.com:8080" };

        using var handler = TelegramHttpClientFactory.CreateHandler(options);

        handler.Proxy.ShouldBeOfType<WebProxy>().Credentials.ShouldBeNull();
    }

    [Fact]
    public void Create_WithInvalidAddress_ThrowsUriFormatException()
    {
        var options = new TelegramProxyOptions { Address = "not a uri" };

        _ = Should.Throw<UriFormatException>(() => TelegramHttpClientFactory.Create(options));
    }

    [Fact]
    public void AddJoinRpgTelegram_WithProxy_LogsProxyWithoutSecrets()
    {
        const string botSecret = "bot-secret";
        const string proxyPassword = "proxy-password";
        using var loggerProvider = new ListLoggerProvider();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = botSecret,
            ["Telegram:Proxy:Address"] = "http://proxy.example.com:8080",
            ["Telegram:Proxy:Username"] = "proxy-user",
            ["Telegram:Proxy:Password"] = proxyPassword,
        }).Build();
        var services = new ServiceCollection()
            .AddLogging(builder => builder.AddProvider(loggerProvider))
            .AddJoinRpgTelegram(configuration);
        using var provider = services.BuildServiceProvider();

        using var client = provider.GetRequiredService<IHttpClientFactory>()
            .CreateClient(TelegramHttpClientFactory.HttpClientName);

        var logs = string.Join('\n', loggerProvider.Messages);
        logs.ShouldContain("http://proxy.example.com:8080");
        logs.ShouldContain("proxy-user");
        logs.ShouldNotContain(botSecret);
        logs.ShouldNotContain(proxyPassword);
        logs.ShouldNotContain($"123:{botSecret}");
    }

    private sealed class ListLoggerProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
