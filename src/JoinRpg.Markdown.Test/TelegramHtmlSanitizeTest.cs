namespace JoinRpg.Markdown.Test;

public class TelegramHtmlSanitizeTest
{
    [Fact]
    public void ToTelegramHtmlString_KeepsBlocksForPreparer()
    {
        // Абзацы в пустые строки превращает ITelegramHtmlPreparer, здесь блоки остаются как есть.
        var message = new MarkdownString("Добрый день!\n\nЭто тестовое сообщение").ToTelegramHtmlString();

        message.Contents.ShouldBe("<p>Добрый день!</p>\n<p>Это тестовое сообщение</p>");
    }
}
