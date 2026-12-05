using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace JoinRpg.Common.Telegram;

internal static class TelegramHtmlTruncator
{
    private const int MaxVisibleLength = 4096;
    private const string Suffix = "...";

    public static string Truncate(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var body = document.Body;
        if (body is null || body.TextContent.EnumerateRunes().Count() <= MaxVisibleLength)
        {
            return html;
        }

        var remaining = MaxVisibleLength - Suffix.Length;
        foreach (var text in body.Descendants<IText>().ToArray())
        {
            var length = text.Data.EnumerateRunes().Count();
            if (length <= remaining)
            {
                remaining -= length;
                continue;
            }

            text.Data = TakePrefix(text.Data, remaining);
            RemoveFollowingContent(text, body);
            RemoveEmptyAncestors(text, body);
            body.AppendChild(document.CreateTextNode(Suffix));
            return body.InnerHtml;
        }

        return body.InnerHtml;
    }

    private static string TakePrefix(string value, int maxRunes)
    {
        var runes = 0;
        var chars = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (runes == maxRunes)
            {
                break;
            }

            chars += rune.Utf16SequenceLength;
            runes++;
        }

        return value[..chars];
    }

    private static void RemoveFollowingContent(INode node, IElement body)
    {
        var current = node;
        while (current != body && current.Parent is not null)
        {
            while (current.NextSibling is { } next)
            {
                current.Parent.RemoveChild(next);
            }

            current = current.Parent;
        }
    }

    private static void RemoveEmptyAncestors(INode node, IElement body)
    {
        var current = node;
        while (current != body && IsEmpty(current))
        {
            var parent = current.Parent;
            parent?.RemoveChild(current);
            if (parent is null)
            {
                return;
            }

            current = parent;
        }
    }

    private static bool IsEmpty(INode node)
        => node is IText text ? text.Data.Length == 0 : node.ChildNodes.Length == 0;
}
