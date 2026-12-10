using System.Collections.Concurrent;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Vereyon.Web;

namespace JoinRpg.Common.Telegram;

internal sealed class TelegramHtmlPreparer : ITelegramHtmlPreparer
{
    private const string BlockElements = "p, div, ul, ol, li, blockquote, pre, h1, h2, h3, h4, h5, h6";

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
            sanitized = sanitizer.Sanitize(normalized).TrimEnd('\r', '\n');
        }
        finally
        {
            sanitizers.Add(sanitizer);
        }

        return new TelegramHtmlString(TelegramHtmlTruncator.Truncate(sanitized));
    }

    private static string Normalize(string html)
    {
        var document = new HtmlParser().ParseDocument(html);
        var body = document.Body;
        if (body is null)
        {
            return html;
        }

        foreach (var lineBreak in body.QuerySelectorAll("br").ToArray())
        {
            lineBreak.Replace(document.CreateTextNode("\n"));
        }

        foreach (var block in body.QuerySelectorAll(BlockElements).ToArray())
        {
            if (block.NextSibling is null || StartsWithNewline(block.NextSibling))
            {
                continue;
            }

            block.Parent?.InsertBefore(document.CreateTextNode("\n"), block.NextSibling);
        }

        return body.InnerHtml;
    }

    private static bool StartsWithNewline(INode node)
        => node is IText text && text.Data.Length > 0 && text.Data[0] is '\r' or '\n';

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
