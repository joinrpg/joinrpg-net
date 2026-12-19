using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Posting;
using JoinRpg.Helpers.Test;

namespace JoinRpg.DomainTypes.Test;

public class JsonRoundTripTests
{
    [Fact]
    public void CaptainAccessRuleShouldRoundTripThroughJson()
    {
        var instance = new CaptainAccessRule(new CharacterGroupIdentification(1, 1), new UserIdentification(1), false);
        instance.ShouldRoundTripThroughJson();
    }

    [Fact]
    public void PostingChannelInfoShouldRoundTripThroughJson()
    {
        // Грид каналов рекламы — WebAssemblyPrerendered-остров: Model сериализуется между
        // сервером и WASM-клиентом, Settings при этом объявлен базовым PostingChannelSettings
        var instance = new PostingChannelInfo(
            new PostingChannelIdentification(1),
            "Канал",
            BoundProjectId: null,
            new TelegramChannelSettings(new TelegramChatId(-100111)),
            IsActive: true);
        instance.ShouldRoundTripThroughJson();
    }

    [Fact]
    public void PostingChannelInfoWithThreadShouldRoundTripThroughJson()
    {
        var instance = new PostingChannelInfo(
            new PostingChannelIdentification(1),
            "Тема форума",
            BoundProjectId: null,
            new TelegramChannelSettings(new TelegramChatId(-100111), new TelegramMessageThreadId(42)),
            IsActive: true);
        instance.ShouldRoundTripThroughJson();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(42)]
    public void TelegramSendTargetShouldRoundTripThroughJson(int? messageThreadId)
    {
        // Диалог создания канала рекламы получает адресат из webapi ResolveLink в WASM-острове
        var instance = new TelegramSendTarget(new TelegramChatId(-100111), TelegramMessageThreadId.FromOptional(messageThreadId));
        instance.ShouldRoundTripThroughJson();
    }
}
