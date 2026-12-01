using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramServiceFactoryTest
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("default")]
    public void GetSender_WithDefaultBotKey_ReturnsDefaultSender(string? botKey)
    {
        var fixture = new FactoryFixture("default");

        fixture.Factory.GetSender(botKey).ShouldBeSameAs(fixture.Sender);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("default")]
    public void GetBotInfo_WithDefaultBotKey_ReturnsDefaultBotInfo(string? botKey)
    {
        var fixture = new FactoryFixture("default");

        fixture.Factory.GetBotInfo(botKey).ShouldBeSameAs(fixture.BotInfo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("default")]
    public void GetChats_WithDefaultBotKey_ReturnsDefaultChats(string? botKey)
    {
        var fixture = new FactoryFixture("default");

        fixture.Factory.GetChats(botKey).ShouldBeSameAs(fixture.Chats);
    }

    [Theory]
    [InlineData("other")]
    [InlineData("Default")]
    [InlineData(" default")]
    public void GetSender_WithNonMatchingBotKey_ThrowsArgumentException(string botKey)
    {
        var fixture = new FactoryFixture("default");

        _ = Should.Throw<ArgumentException>(() => fixture.Factory.GetSender(botKey));
    }

    [Fact]
    public void GetBotInfo_WithNonMatchingBotKey_ThrowsArgumentException()
    {
        var fixture = new FactoryFixture("default");

        _ = Should.Throw<ArgumentException>(() => fixture.Factory.GetBotInfo("other"));
    }

    [Fact]
    public void GetChats_WithNonMatchingBotKey_ThrowsArgumentException()
    {
        var fixture = new FactoryFixture("default");

        _ = Should.Throw<ArgumentException>(() => fixture.Factory.GetChats("other"));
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
    public void AddJoinRpgTelegram_RegistersDefaultServiceFactory()
    {
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["Telegram:BotKey"] = "default",
        });
        var sender = new FakeTelegramSender();
        var botInfo = new FakeTelegramBotInfoProvider();
        var chats = new FakeTelegramChatService();
        var services = new ServiceCollection()
            .AddJoinRpgTelegram(configuration)
            .AddSingleton<ITelegramSender>(sender)
            .AddSingleton<ITelegramBotInfoProvider>(botInfo)
            .AddSingleton<ITelegramChatService>(chats);

        using var provider = services.BuildServiceProvider();

        var factory = provider.GetRequiredService<ITelegramServiceFactory>();
        factory.GetSender().ShouldBeSameAs(sender);
        factory.GetBotInfo().ShouldBeSameAs(botInfo);
        factory.GetChats().ShouldBeSameAs(chats);
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> values)
    {
        var configuration = BuildConfiguration(values);
        return new ServiceCollection().AddJoinRpgTelegram(configuration).BuildServiceProvider();
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values)
        => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private sealed class FactoryFixture
    {
        public FactoryFixture(string botKey)
        {
            var services = new ServiceCollection()
                .AddSingleton<ITelegramSender>(Sender)
                .AddSingleton<ITelegramBotInfoProvider>(BotInfo)
                .AddSingleton<ITelegramChatService>(Chats)
                .BuildServiceProvider();
            Factory = new TelegramServiceFactory(
                Options.Create(new TelegramBotOptions { BotKey = botKey }),
                services);
        }

        public FakeTelegramSender Sender { get; } = new();
        public FakeTelegramBotInfoProvider BotInfo { get; } = new();
        public FakeTelegramChatService Chats { get; } = new();

        public TelegramServiceFactory Factory { get; }
    }

    private sealed class FakeTelegramSender : ITelegramSender
    {
        public Task<TelegramSendResult> SendAsync(
            TelegramOutgoingMessage message,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeTelegramBotInfoProvider : ITelegramBotInfoProvider
    {
        public Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeTelegramChatService : ITelegramChatService
    {
        public Task<TelegramRecentChatsResult> GetRecentChatsAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TelegramChatAccessResult> CheckAccessAsync(
            PrimitiveTypes.TelegramChatId chatId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
