using System.Diagnostics.CodeAnalysis;
using JoinRpg.Common.PrimitiveTypes;
using Markdig.Syntax;

namespace JoinRpg.Markdown;

/// <summary>
/// Some utility functions that allows to transform markdown string to other markdown strings
/// </summary>
public static class MarkdownTransformations
{
    /// <summary>
    /// Return X first words from markdown (keeping formating).
    /// TODO: That method could be improved and unit tested
    /// </summary>
    [return: NotNullIfNotNull(nameof(markdownString))]
    public static MarkdownString? TakeWords(this MarkdownString? markdownString, int words)
    {
        if (markdownString?.Value == null)
        {
            return null;
        }
        var w = words;
        var str = markdownString.Value;
        var idx = 0;
        while (w > 0 && idx < str.Length)
        {
            if (str[idx] == '\n')
            {
                break;
            }
            if (char.IsWhiteSpace(str[idx]))
            {
                w--;
            }
            idx++;
        }
        if (str.Length == idx)
        {
            return markdownString;
        }
        var mdContents = str[..idx] + "...";

        return new MarkdownString(mdContents);
    }

    /// <summary>
    /// Return diffs between 2 strings.
    /// TODO: not implemented yet
    /// </summary>
    public static MarkdownString HighlightDiffPlaceholder(string newString, string oldString)
    {
        //TODO: look for diff algorithms
        return new MarkdownString(newString);
    }

    /// <summary>
    /// Return diffs between 2 strings.
    /// TODO: not implemented yet
    /// </summary>
    public static MarkdownString HighlightDiffPlaceholder(MarkdownString newString,
        MarkdownString oldString) =>
        //TODO: look for diff algorithms
        newString;

    /// <summary>
    /// Возвращает значение по умолчанию, если markdown пуст.
    /// </summary>
    public static MarkdownString WithDefaultStringValue(
        this MarkdownString? value,
        string defaultValue)
    {
        ArgumentNullException.ThrowIfNull(defaultValue);

        return (value is null || string.IsNullOrEmpty(value.Value)) ? new MarkdownString(defaultValue) : value;
    }

    /// <summary>
    /// Дописывает последним отдельным абзацем строку курсивом — так, чтобы её было видно, каким бы ни был
    /// текст перед ней.
    /// </summary>
    /// <remarks>
    /// Список, цитату и таблицу завершает пустая строка. А незакрытый блок кода поглотил бы абзац, поэтому
    /// он сначала закрывается. Незакрытый HTML (<c>&lt;!--</c>, <c>&lt;pre&gt;</c>, <c>&lt;iframe&gt;</c>) прячет
    /// всё после себя или вбирает в себя, и закрыть его надёжно нельзя — тогда каждая <c>&lt;</c> в тексте
    /// заменяется на <c>&amp;lt;</c>. Вне кода теги после этого видны как обычные символы, а внутри блоков и
    /// строк кода читатель увидит саму запись <c>&amp;lt;</c>: код markdown не раскодирует.
    /// </remarks>
    /// <param name="markdown">Исходный текст.</param>
    /// <param name="line">Строка простого текста, без разметки.</param>
    public static string AppendItalicParagraph(this string markdown, string line)
    {
        var result = Append(markdown);
        return IsLastTopLevelParagraph(result) ? result : Append(markdown.Replace("<", "&lt;"));

        string Append(string text) => $"{CloseCodeBlock(text.TrimEnd())}\n\n*{line}*";

        // Именно конец, а не вхождение: такую же строку можно подложить в атрибут, а незакрытый элемент
        // закроется уже после абзаца.
        bool IsLastTopLevelParagraph(string text)
            => new MarkdownString(text).ToHtmlString().Value.TrimEnd().EndsWith($"<p><em>{line}</em></p>", StringComparison.Ordinal);
    }

    private static string CloseCodeBlock(string markdown)
        => MarkDownRendererFacade.Parse(markdown).LastChild is FencedCodeBlock { ClosingFencedCharCount: 0 } block
            ? $"{markdown}\n{new string(block.FencedChar, block.OpeningFencedCharCount)}"
            : markdown;
}
