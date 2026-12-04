using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramServiceFactoryTest
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("default")]
    public void GetSender_WithDefaultBotKey_ReturnsSender(string? botKey)
    {
        var factory = CreateFactory("default");

        _ = factory.GetSender(botKey).ShouldBeOfType<TelegramSender>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("default")]
    public void GetBotInfo_WithDefaultBotKey_ReturnsBotInfo(string? botKey)
    {
        var factory = CreateFactory("default");

        _ = factory.GetBotInfo(botKey).ShouldBeOfType<TelegramBotInfoProvider>();
    }

    [Theory]
    [InlineData("other")]
    [InlineData("Default")]
    [InlineData(" default")]
    public void GetSender_WithNonMatchingBotKey_ThrowsArgumentException(string botKey)
    {
        var factory = CreateFactory("default");

        _ = Should.Throw<ArgumentException>(() => factory.GetSender(botKey));
    }

    [Fact]
    public void GetBotInfo_WithNonMatchingBotKey_ThrowsArgumentException()
    {
        var factory = CreateFactory("default");

        _ = Should.Throw<ArgumentException>(() => factory.GetBotInfo("other"));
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

    private static TelegramServiceFactory CreateFactory(string botKey)
        => new(
            Options.Create(new TelegramBotOptions { BotKey = botKey, Enabled = false }),
            new ThrowingHttpClientFactory(),
            NullLoggerFactory.Instance);

    // Выключенный бот не создаёт HttpClient: фабрика лишь выбирает бота и собирает сервис.
    private sealed class ThrowingHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new NotSupportedException();
    }
}
