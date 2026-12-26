namespace JoinRpg.Markdown.Test;

/// <summary>Дописанная строка видна отдельным абзацем, чем бы ни заканчивался текст.</summary>
public class AppendItalicParagraphTest
{
    private const string Line = "Пометка";
    private const string RenderedLine = "<p><em>Пометка</em></p>";

    [Theory]
    [InlineData("Текст", "Текст\n\n*Пометка*")]
    [InlineData("Текст  \r\n\r\n", "Текст\n\n*Пометка*")]
    [InlineData("```\ncode\n```", "```\ncode\n```\n\n*Пометка*")]
    [InlineData("```\ncode", "```\ncode\n```\n\n*Пометка*")]
    [InlineData("Текст\n~~~~sql\ncode\n~~~", "Текст\n~~~~sql\ncode\n~~~\n~~~~\n\n*Пометка*")]
    [InlineData("Сравни: 1 < 2", "Сравни: 1 < 2\n\n*Пометка*")]
    public void Source(string markdown, string expected) => markdown.AppendItalicParagraph(Line).ShouldBe(expected);

    /// <summary>Закрытый HTML и код с «&lt;» строку не прячут, поэтому остаются как есть.</summary>
    [Theory]
    [InlineData("<b>жирный</b>")]
    [InlineData("- <b>пункт</b>\n- пункт")]
    [InlineData("1. пункт\n   - <b>вложенный</b>")]
    [InlineData("> <b>цитата</b>")]
    [InlineData("a | b\n--|--\n<b>1</b> | 2")]
    [InlineData("```\na < b\n```")]
    [InlineData("    a < b")]
    [InlineData("Код `a < b`")]
    [InlineData("<!-- закрыт --> Текст")]
    [InlineData("<iframe src=\"https://www.youtube.com/embed/x\"></iframe>")]
    [InlineData("<img src=\"https://x/a.png\" alt=\"картинка\">")]
    public void HarmlessText_IsNotEscaped(string markdown)
        => markdown.AppendItalicParagraph(Line).ShouldBe($"{markdown}\n\n*{Line}*");

    [Theory]
    [InlineData("Текст")]
    [InlineData("Не закрыто **жирное")]
    [InlineData("- пункт\n- пункт")]
    [InlineData("- пункт\n  ```\n  code")]
    [InlineData("> цитата")]
    [InlineData("> ```\n> code")]
    [InlineData("    код отступом")]
    [InlineData("a | b\n--|--\n1 | 2")]
    [InlineData("# Заголовок")]
    [InlineData("```\ncode")]
    [InlineData("~~~~\ncode\n~~~")]
    public void IsLastParagraph(string markdown)
        => Render(markdown.AppendItalicParagraph(Line)).TrimEnd().ShouldEndWith(RenderedLine);

    /// <summary>Незакрытый HTML спрятал бы строку, поэтому такие теги показываются текстом.</summary>
    [Theory]
    [InlineData("Начало <!-- комментарий", "Начало")]
    [InlineData("<!-- комментарий", "комментарий")]
    [InlineData("<script>\nalert(1)", "alert(1)")]
    [InlineData("Начало <script>", "Начало")]
    [InlineData("<pre>\nтекст", "текст")]
    [InlineData("<textarea>\nтекст", "текст")]
    [InlineData("<details>\nтекст", "текст")]
    [InlineData("<!--\n```\nкод", "код")]
    [InlineData("<iframe src=\"https://www.youtube.com/embed/x\">", "youtube")]
    // Подложенная в атрибут копия строки за саму строку не считается.
    [InlineData("<img src=\"https://x/a.png\" alt=\"<em>Пометка</em>\">\n\n<!--", "alt=")]
    [InlineData("<img src=\"https://x/a.png\" alt=\"<p><em>Пометка</em></p>\">\n\n<!--", "alt=")]
    public void UnclosedHtml_DoesNotHideLine(string markdown, string visibleText)
    {
        var html = Render(markdown.AppendItalicParagraph(Line));

        html.TrimEnd().ShouldEndWith(RenderedLine);
        html.ShouldContain(visibleText);
    }

    private static string Render(string markdown) => new MarkdownString(markdown).ToHtmlString().Value;
}
