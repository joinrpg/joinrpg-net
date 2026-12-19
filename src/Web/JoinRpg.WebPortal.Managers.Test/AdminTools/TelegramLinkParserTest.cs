using JoinRpg.Web.AdminTools.Advertisement;
using JoinRpg.WebPortal.Managers.AdminTools;

namespace JoinRpg.WebPortal.Managers.Test.AdminTools;

public class TelegramLinkParserTest
{
    [Theory]
    [InlineData("@channel_a")]
    [InlineData(" @channel_a ")]
    [InlineData("t.me/channel_a")]
    [InlineData("https://t.me/channel_a")]
    [InlineData("http://telegram.me/channel_a/")]
    [InlineData("https://t.me/s/channel_a")]
    public void Parse_PublicChat_ReturnsUsername(string link) =>
        TelegramLinkParser.Parse(link).ShouldBe(new TelegramLink(null, "channel_a", null, null, null));

    [Theory]
    [InlineData("-123456789", -123456789)]
    [InlineData(" -1001234567890 ", -1001234567890)]
    public void Parse_ChatId_ReturnsChatId(string link, long chatId) =>
        TelegramLinkParser.Parse(link).ShouldBe(new TelegramLink(new TelegramChatId(chatId), null, null, null, null));

    [Fact]
    public void Parse_PublicMessage_ReturnsNumber() =>
        TelegramLinkParser.Parse("https://t.me/channel_a/42?single").ShouldBe(new TelegramLink(null, "channel_a", 42, null, null));

    [Fact]
    public void Parse_PublicMessageInTopic_ReturnsBothNumbers() =>
        TelegramLinkParser.Parse("https://t.me/forum_v/7/100").ShouldBe(new TelegramLink(null, "forum_v", 7, 100, null));

    [Fact]
    public void Parse_PrivateLink_ConvertsToChatId() =>
        TelegramLinkParser.Parse("https://t.me/c/1234567890/7/100")
            .ShouldBe(new TelegramLink(new TelegramChatId(-1001234567890), null, 7, 100, null));

    [Fact]
    public void Parse_PrivateLinkWithThreadParameter_ReturnsThread() =>
        TelegramLinkParser.Parse("https://t.me/c/1234567890/100?thread=7")
            .ShouldBe(new TelegramLink(new TelegramChatId(-1001234567890), null, 100, null, 7));

    [Theory]
    [InlineData("https://t.me/+AbCdEf123")]
    [InlineData("https://t.me/joinchat/AbCdEf123")]
    public void Parse_InviteLink_RefusesWithHint(string link) =>
        Should.Throw<PostingChannelActionRefusedException>(() => TelegramLinkParser.Parse(link))
            .Message.ShouldStartWith("Ссылка-приглашение не подходит");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("@")]
    [InlineData("channel a")]
    [InlineData("https://example.com/channel_a")]
    [InlineData("ftp://t.me/channel_a")]
    [InlineData("https://t.me/")]
    [InlineData("https://t.me/abc")]
    [InlineData("https://t.me/канал")]
    [InlineData("https://t.me/c/")]
    [InlineData("https://t.me/c/abc/1")]
    [InlineData("https://t.me/c/1000000000000")]
    [InlineData("https://t.me/c/9223372036854775807")]
    [InlineData("12345")]
    [InlineData("0")]
    [InlineData("https://t.me/channel_a/abc")]
    [InlineData("https://t.me/channel_a/0")]
    [InlineData("https://t.me/channel_a/1/2/3")]
    public void Parse_NotATelegramChatLink_Refuses(string? link) =>
        Should.Throw<PostingChannelActionRefusedException>(() => TelegramLinkParser.Parse(link))
            .Message.ShouldStartWith("Не похоже на ссылку на канал или чат Telegram");
}
