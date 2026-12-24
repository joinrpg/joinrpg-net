using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramServiceFactoryTest
{
    [Theory]
    [InlineData(null)]
    [InlineData("default")]
    public void GetSender_WithDefaultBotKey_ReturnsSender(string? botKey)
    {
        var factory = CreateFactory("default");

        _ = factory.GetSender(ToKey(botKey)).ShouldBeOfType<TelegramSender>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("default")]
    public void GetBotInfo_WithDefaultBotKey_ReturnsBotInfo(string? botKey)
    {
        var factory = CreateFactory("default");

        _ = factory.GetBotInfo(ToKey(botKey)).ShouldBeOfType<TelegramBotInfoProvider>();
    }

    [Theory]
    [InlineData("other")]
    [InlineData("Default")]
    public void GetSender_WithNonMatchingBotKey_ThrowsArgumentException(string botKey)
    {
        var factory = CreateFactory("default");

        _ = Should.Throw<ArgumentException>(() => factory.GetSender(new TelegramBotKey(botKey)));
    }

    [Fact]
    public void GetBotInfo_WithNonMatchingBotKey_ThrowsArgumentException()
    {
        var factory = CreateFactory("default");

        _ = Should.Throw<ArgumentException>(() => factory.GetBotInfo(new TelegramBotKey("other")));
    }

    [Fact]
    public void GetSender_WithBotKeyWhenNoKeyConfigured_ThrowsArgumentException()
    {
        var factory = CreateFactory(botKey: null);

        _ = Should.Throw<ArgumentException>(() => factory.GetSender(new TelegramBotKey("default")));
    }

    [Fact]
    public void AddJoinRpgTelegram_BindsTypedBotIdAndBotKey()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = "bot-secret",
            ["Telegram:BotKey"] = "main",
        });

        var options = provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value;
        options.BotId.ShouldBe(new TelegramChatId(123));
        options.BotKey.ShouldBe(new TelegramBotKey("main"));
    }

    [Fact]
    public void AddJoinRpgTelegram_WithoutCredentialsAndEnabled_DisablesBot()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>());

        provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value.IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void AddJoinRpgTelegram_WithCredentialsAndNullEnabled_EnablesBot()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = "bot-secret",
        });

        provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value.IsEnabled.ShouldBeTrue();
    }

    [Fact]
    public void AddJoinRpgTelegram_WithEnabledAndMissingSecret_FailsOptionsValidation()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:Enabled"] = "true",
        });

        _ = Should.Throw<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value);
    }

    [Theory]
    [InlineData("123", null)]
    [InlineData(null, "bot-secret")]
    public void AddJoinRpgTelegram_WithPartialCredentialsAndNullEnabled_FailsOptionsValidation(
        string? botId,
        string? botSecret)
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = botId,
            ["Telegram:BotSecret"] = botSecret,
        });

        _ = Should.Throw<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value);
    }

    [Fact]
    public void AddJoinRpgTelegram_WithDisabledAndCredentials_DisablesBot()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = "bot-secret",
            ["Telegram:Enabled"] = "false",
        });

        provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value.IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void AddJoinRpgTelegram_WithoutProxySections_HasNoProxy()
        => BindProxy([]).ShouldBeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AddJoinRpgTelegram_WithoutOutboundProxyAddress_UsesTelegramProxy(string? outboundAddress)
    {
        var proxy = BindProxy(new Dictionary<string, string?>
        {
            ["OutboundProxy:Address"] = outboundAddress,
            ["Telegram:Proxy:Address"] = "http://old.example.com:8080",
            ["Telegram:Proxy:Username"] = "old-user",
            ["Telegram:Proxy:Password"] = "old-password",
        }).ShouldNotBeNull();

        proxy.Address.ShouldBe("http://old.example.com:8080");
        proxy.Username.ShouldBe("old-user");
        proxy.Password.ShouldBe("old-password");
    }

    [Fact]
    public void AddJoinRpgTelegram_WithOnlyOutboundProxy_UsesIt()
    {
        var proxy = BindProxy(new Dictionary<string, string?>
        {
            ["OutboundProxy:Address"] = "socks5://new.example.com:1080",
            ["OutboundProxy:Username"] = "new-user",
            ["OutboundProxy:Password"] = "new-password",
        }).ShouldNotBeNull();

        proxy.Address.ShouldBe("socks5://new.example.com:1080");
        proxy.Username.ShouldBe("new-user");
        proxy.Password.ShouldBe("new-password");
    }

    [Fact]
    public void AddJoinRpgTelegram_WithBothProxies_TakesOutboundProxyWithoutOldCredentials()
    {
        var proxy = BindProxy(new Dictionary<string, string?>
        {
            ["OutboundProxy:Address"] = "socks5://new.example.com:1080",
            ["Telegram:Proxy:Address"] = "http://old.example.com:8080",
            ["Telegram:Proxy:Username"] = "old-user",
            ["Telegram:Proxy:Password"] = "old-password",
        }).ShouldNotBeNull();

        proxy.Address.ShouldBe("socks5://new.example.com:1080");
        proxy.Username.ShouldBeNull();
        proxy.Password.ShouldBeNull();
    }

    private static TelegramProxyOptions? BindProxy(Dictionary<string, string?> values)
    {
        using var provider = BuildProvider(values);
        return provider.GetRequiredService<IOptions<TelegramBotOptions>>().Value.Proxy;
    }

    [Fact]
    public void AddJoinRpgTelegram_DoesNotRegisterBotServicesBypassingFactory()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>());

        provider.GetService<ITelegramSender>().ShouldBeNull();
        provider.GetService<ITelegramBotInfoProvider>().ShouldBeNull();
        _ = provider.GetRequiredService<ITelegramServiceFactory>();
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> values)
    {
        var configuration = BuildConfiguration(values);
        return new ServiceCollection().AddJoinRpgTelegram(configuration).BuildServiceProvider();
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
        => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static TelegramBotKey? ToKey(string? botKey) => botKey is null ? null : new TelegramBotKey(botKey);

    private static TelegramServiceFactory CreateFactory(string? botKey)
        => new(
            Options.Create(new TelegramBotOptions { BotKey = ToKey(botKey), Enabled = false }),
            new ThrowingHttpClientFactory(),
            NullLoggerFactory.Instance);

    // Выключенный бот не создаёт HttpClient: фабрика лишь выбирает бота и собирает сервис.
    private sealed class ThrowingHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new NotSupportedException();
    }
}
