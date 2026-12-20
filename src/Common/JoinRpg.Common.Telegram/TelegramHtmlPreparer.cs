using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Vereyon.Web;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramHtmlPreparer : ITelegramHtmlPreparer
{
    private static readonly HashSet<string> BlockElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "ul", "ol", "li", "blockquote", "pre", "h1", "h2", "h3", "h4", "h5", "h6",
    };

    private static readonly char[] LayoutWhitespace = [' ', '\t', '\r', '\n'];

    private readonly ConcurrentBag<HtmlSanitizer> sanitizers = [];

    public TelegramHtmlString Prepare(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        var normalized = Normalize(html);
        if (!sanitizers.TryTake(out var sanitizer))
        {
            sanitizer = CreateSanitizer();
        }

        string sanitized;
        try
        {
            sanitized = sanitizer.Sanitize(normalized);
        }
        finally
        {
            sanitizers.Add(sanitizer);
        }

        // Разделители ставятся до санитайзера: если он затем убрал крайний блок (заголовок, таблицу,
        // пустой абзац), переносы остаются на краях текста.
        var collapsed = CollapseEmptyLines(sanitized).Trim('\r', '\n');
        return new TelegramHtmlString(TelegramHtmlTruncator.Truncate(collapsed));
    }

    /// <summary>
    /// Telegram не понимает блочные теги, а санитайзер их выбрасывает (кроме pre и blockquote).
    /// Пока теги на месте, заменяем разметку блоков текстом: маркеры пунктов списков и переносы строк.
    /// Переносы, которые стояли в исходном HTML между блоками, — это форматирование исходника,
    /// их убираем и ставим ровно столько, сколько нужно.
    /// </summary>
    private static string Normalize(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var body = document.Body;
        if (body is null)
        {
            return html;
        }

        ReplaceLineBreaks(document, body);
        TrimLayoutWhitespace(body);
        AddListMarkers(document, body);
        AddBlockSeparators(document, body);

        return body.InnerHtml;
    }

    /// <summary>
    /// &lt;br&gt; превращаем в перенос. Если за ним уже идёт перенос (Markdig выводит
    /// жёсткий перенос как <c>&lt;br /&gt;\n</c>), второй не добавляем, иначе вышла бы пустая строка.
    /// </summary>
    private static void ReplaceLineBreaks(IDocument document, IElement body)
    {
        foreach (var lineBreak in body.QuerySelectorAll("br").ToArray())
        {
            if (GetFollowingNode(lineBreak) is IText next && next.Data.Length > 0 && next.Data[0] == '\n')
            {
                lineBreak.Remove();
            }
            else
            {
                lineBreak.Replace(document.CreateTextNode("\n"));
            }
        }
    }

    /// <summary>
    /// Узел, идущий в тексте сразу после <paramref name="node"/>: если тот последний внутри
    /// inline-элемента (<c>&lt;b&gt;a&lt;br&gt;&lt;/b&gt;\n</c>), — следующий за этим элементом.
    /// </summary>
    private static INode? GetFollowingNode(INode node)
    {
        var current = node;
        while (current.NextSibling is null && current.Parent is IElement parent && !IsBlock(parent) && parent.LocalName != "body")
        {
            current = parent;
        }

        return current.NextSibling;
    }

    /// <summary>
    /// Убирает пробелы и переносы на границах блоков: между соседними блоками, в начале и в конце блока.
    /// </summary>
    private static void TrimLayoutWhitespace(INode parent)
    {
        var isBlockParent = parent is IElement parentElement && IsBlock(parentElement);
        var children = parent.ChildNodes.ToArray();
        for (var i = 0; i < children.Length; i++)
        {
            switch (children[i])
            {
                case IText text:
                    var data = text.Data;
                    if (i == 0 ? isBlockParent : IsBlock(children[i - 1]))
                    {
                        data = data.TrimStart(LayoutWhitespace);
                    }

                    if (i == children.Length - 1 ? isBlockParent : IsBlock(children[i + 1]))
                    {
                        data = data.TrimEnd(LayoutWhitespace);
                    }

                    if (data.Length == 0)
                    {
                        text.Remove();
                    }
                    else if (data.Length != text.Data.Length)
                    {
                        text.Data = data;
                    }

                    break;
                case IElement element when !IsPre(element):
                    TrimLayoutWhitespace(element);
                    break;
            }
        }
    }

    /// <summary>
    /// Пункт списка получает маркер: «• » в ul, номер в ol (с учётом атрибута start).
    /// </summary>
    private static void AddListMarkers(IDocument document, IElement body)
    {
        foreach (var item in body.QuerySelectorAll("li").ToArray())
        {
            // В «рыхлом» списке текст пункта лежит в <p> — маркер ставим внутрь, перед текстом.
            var target = (INode)item;
            while (target.FirstChild is IElement { LocalName: "p" or "div" } first)
            {
                target = first;
            }

            // Пункт, который сразу начинается вложенным списком, иначе дал бы пустую строку «• ».
            if (target.FirstChild is IElement { LocalName: "ul" or "ol" })
            {
                continue;
            }

            _ = target.InsertBefore(document.CreateTextNode(GetMarker(item)), target.FirstChild);
        }
    }

    private static string GetMarker(IElement item)
    {
        if (item.ParentElement is not { LocalName: "ol" } list)
        {
            return "• ";
        }

        var start = int.TryParse(list.GetAttribute("start"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 1;
        var index = list.Children.Where(child => child.LocalName == "li").TakeWhile(child => child != item).Count();
        return string.Create(CultureInfo.InvariantCulture, $"{start + index}. ");
    }

    /// <summary>
    /// Между соседними узлами, хотя бы один из которых блок, ставит перенос: пустую строку после
    /// абзацев, списков, цитат, кода и заголовков, одиночный перенос — между пунктами списка,
    /// перед вложенным списком и после div (div обычно оборачивает одну строку).
    /// </summary>
    private static void AddBlockSeparators(IDocument document, INode parent)
    {
        var children = parent.ChildNodes.ToArray();
        for (var i = 0; i < children.Length; i++)
        {
            if (i > 0)
            {
                var newlines = Math.Max(GetSeparatorNewlines(children[i - 1]), GetSeparatorNewlines(children[i]));
                if (newlines > 0)
                {
                    _ = parent.InsertBefore(document.CreateTextNode(new string('\n', newlines)), children[i]);
                }
            }

            if (children[i] is IElement element && !IsPre(element))
            {
                AddBlockSeparators(document, element);
            }
        }
    }

    private static int GetSeparatorNewlines(INode node) => node switch
    {
        IElement { LocalName: "li" or "div" } => 1,
        IElement { LocalName: "ul" or "ol", ParentElement.LocalName: "li" } => 1,
        IElement element when IsBlock(element) => 2,
        _ => 0,
    };

    private static bool IsBlock(INode node) => node is IElement element && BlockElements.Contains(element.LocalName);

    private static bool IsPre(IElement element) => element.LocalName == "pre";

    /// <summary>
    /// Три и больше переносов подряд схлопывает в два — вне &lt;pre&gt;, где переносы значимы.
    /// </summary>
    private static string CollapseEmptyLines(string html)
    {
        const string PreOpen = "<pre>";
        const string PreClose = "</pre>";

        var result = new StringBuilder(html.Length);
        var position = 0;
        while (position < html.Length)
        {
            var preStart = html.IndexOf(PreOpen, position, StringComparison.Ordinal);
            var textEnd = preStart < 0 ? html.Length : preStart;
            AppendCollapsed(result, html.AsSpan(position, textEnd - position));
            if (preStart < 0)
            {
                break;
            }

            var preEnd = html.IndexOf(PreClose, preStart, StringComparison.Ordinal);
            preEnd = preEnd < 0 ? html.Length : preEnd + PreClose.Length;
            _ = result.Append(html, preStart, preEnd - preStart);
            position = preEnd;
        }

        return result.ToString();
    }

    private static void AppendCollapsed(StringBuilder result, ReadOnlySpan<char> text)
    {
        var newlines = 0;
        foreach (var c in text)
        {
            newlines = c == '\n' ? newlines + 1 : 0;
            if (newlines <= 2)
            {
                _ = result.Append(c);
            }
        }
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer
        {
            WhiteListMode = true,
        };
        foreach (var tag in new[] { "b", "strong", "i", "em", "u", "ins", "s", "strike", "del" })
        {
            _ = sanitizer.Tag(tag).RemoveEmpty();
        }

        _ = sanitizer.Tag("a")
            .SetAttribute("target", "_blank")
            .SetAttribute("rel", "nofollow")
            .CheckAttributeUrl("href")
            .RemoveEmpty()
            .NoAttributes(SanitizerOperation.FlattenTag);

        foreach (var tag in new[] { "code", "pre", "blockquote" })
        {
            _ = sanitizer.Tag(tag).RemoveEmpty();
        }

        foreach (var tag in new[] { "p", "div", "span", "ul", "ol", "li" })
        {
            sanitizer.Tag(tag).Flatten();
        }

        return sanitizer;
    }
}
