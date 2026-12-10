namespace JoinRpg.Markdown.Test;

public class TelegramHtmlSanitizeTest
{
    [Fact]
    public void ToTelegramHtmlString_ParagraphsSeparatedByEmptyLine()
    {
        // Telegram-preparer выбросит <p>, поэтому пустая строка между абзацами должна быть
        // проставлена заранее — иначе весь текст слипнется в одну простыню.
        var message = new MarkdownString("Добрый день!\n\nЭто тестовое сообщение").ToTelegramHtmlString();

        message.Contents.ShouldBe("<p>Добрый день!</p>\n\n<p>Это тестовое сообщение</p>");
    }
}
