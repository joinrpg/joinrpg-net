using JoinRpg.Common.Telegram;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Notifications.Senders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Services.Notifications.Test;

/// <summary>
/// Снапшоты текста, который уходит в Telegram: FormatMessage и затем настоящий ITelegramHtmlPreparer.
/// </summary>
public class VerifyTelegramBody
{
    private static readonly ITelegramHtmlPreparer Preparer = CreatePreparer();

    private static RenderedEntityLink SampleLink => new(
        Markdown: new MarkdownString("Подробнее: [комментарий](https://joinrpg.ru/1/claim/1/edit#comment42)"),
        PlainText: "Подробнее: комментарий: https://joinrpg.ru/1/claim/1/edit#comment42");

    [Theory]
    [InlineData(1, "Заголовок", "Привет!\n\nЭто **тело** сообщения.", false)]
    [InlineData(2, "Заголовок", "Привет!\n\nЭто **тело** сообщения.", true)]
    public Task Html(int num, string header, string body, bool withLink)
    {
        var result = TelegramSenderJobService.FormatMessage(
            header,
            new MarkdownString(body),
            withLink ? SampleLink : null,
            new UserDisplayName("Master", null));

        return Verify(Preparer.Prepare(result.Contents).Contents).UseParameters(num);
    }

    [Theory]
    [InlineData(3, "Заголовок", "Привет!\n\nЭто **тело** сообщения.", false)]
    [InlineData(4, "Заголовок", "Привет!\n\nЭто **тело** сообщения.", true)]
    // Тему рассылки пишет мастер, и спецсимволы markdown/html в ней не должны ломать выделение
    [InlineData(5, "Игра: 1*2_3 <b>", "Привет!", false)]
    // Списки получают маркеры, жёсткий перенос строки не превращается в пустую строку (#6529)
    [InlineData(6, "Заголовок", "Абзац\n\n- один\n- два\n\n3. три\n\nстрока  \nперенос", false)]
    public Task HtmlSkipSignature(int num, string header, string body, bool withLink)
    {
        var result = TelegramSenderJobService.FormatMessage(
            header,
            new MarkdownString(body),
            withLink ? SampleLink : null);

        return Verify(Preparer.Prepare(result.Contents).Contents).UseParameters(num);
    }

    private static ITelegramHtmlPreparer CreatePreparer()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = "bot-secret",
        }).Build();
        return new ServiceCollection()
            .AddJoinRpgTelegram(configuration)
            .BuildServiceProvider()
            .GetRequiredService<ITelegramHtmlPreparer>();
    }
}
