using JoinRpg.Common.PrimitiveTypes;
using Markdig;
using Markdig.Renderers;
using Markdig.Syntax;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Markdown;

/// <summary>
/// Helper that allows to easily render markdown.
/// Работает с бизнес-значением <see cref="MarkdownString"/>. Хранимый
/// <c>MarkdownDbValue</c> приводится к нему неявной конверсией на границе
/// (view-model / read-model), сюда попадает уже record.
/// </summary>
public static class MarkDownRendererFacade
{
    private static readonly string[] entityLinkPrefixes = ["персонаж", "контакты", "группа", "список", "сеткаролей", "экспериментальнаятаблица"];

    private static readonly MarkdownPipeline markdownPipeline = CreatePipeline();

    private static MarkdownPipeline CreatePipeline()
    {
        return new MarkdownPipelineBuilder()
            .UseSoftlineBreakAsHardlineBreak()
            .UseMediaLinks()
            .UseAutoLinks()
            .UsePipeTables()
            .UseEntityLinker(entityLinkPrefixes)
            .Build();
    }

    /// <summary>Разбор тем же пайплайном, что и рендер, — чтобы правила совпадали.</summary>
    internal static MarkdownDocument Parse(string contents) => Markdig.Markdown.Parse(contents, markdownPipeline);

    /// <summary>
    /// Converts markdown to HtmlString with all sanitization
    /// </summary>
    public static MarkupString ToHtmlString(
        this MarkdownString? markdownString,
        ILinkRenderer? renderer = null)
    {
        using var sanitizer = HtmlSanitizers.GetSimple();
        return new MarkupString(sanitizer.Sanitize(PerformRender(markdownString, renderer, Markdig.Markdown.ToHtml)));
    }

    /// <summary>
    /// Превращает Markdown в HTML для Telegram.
    /// </summary>
    /// <remarks>
    /// Блочные теги (абзацы, списки) остаются как есть: перед отправкой результат проходит через
    /// ITelegramHtmlPreparer, который сам превращает их в пустые строки и маркеры пунктов.
    /// </remarks>
    public static TelegramHtmlString ToTelegramHtmlString(
        this MarkdownString? markdownString,
        ILinkRenderer? renderer = null)
        => new(markdownString.ToHtmlString(renderer).Value.TrimEnd());

    /// <summary>
    /// Превращает Markdown в MarkupString, который можно вывести без дополнительного Escape HTML
    /// </summary>
    public static MarkupString ToPlainTextAndEscapeHtml(
        this MarkdownString? markdownString,
        ILinkRenderer? renderer = null)
    {
        using var sanitizer = HtmlSanitizers.GetRemoveAll();
        return new MarkupString(sanitizer.Sanitize(PerformRender(markdownString, renderer, Markdig.Markdown.ToPlainText)));
    }

    /// <summary>
    /// Превращает Markdown в строку, которую можно использовать только при гарантии, что ее не будут трактовать как HTML. При выводе в шаблон
    /// ее необходимо будет экранировать (escape), но как правило это автоматически происходит
    /// </summary>
    public static string ToPlainTextWithoutHtmlEscape(
    this MarkdownString? markdownString,
    ILinkRenderer? renderer = null)
    {
        var result = PerformRender(markdownString, renderer, Markdig.Markdown.ToPlainText);
        if (result.Length > 0 && result[^1] == '\n')
        {
            return result[..^1];
        }
        return result;
    }

    /// <summary>
    /// Директивы (<c>%персонаж12</c>, <c>%список3</c> и т.п.), которые встретятся при рендере текста.
    /// </summary>
    /// <remarks>
    /// Разбор — тем же пайплайном, что и рендер, поэтому правила совпадают (директива только
    /// после пробела, номер больше нуля и т.д.). Нужен, чтобы до рендера загрузить только те
    /// данные, на которые текст действительно ссылается (#6351).
    /// </remarks>
    public static IReadOnlyCollection<EntityLink> ExtractEntityLinks(this MarkdownString? markdownString)
    {
        var collector = new CollectingLinkRenderer();
        _ = PerformRender(markdownString, collector, Markdig.Markdown.ToPlainText);
        return collector.Links;
    }

    private sealed class CollectingLinkRenderer : ILinkRenderer
    {
        public List<EntityLink> Links { get; } = [];

        public string[] LinkTypesToMatch => entityLinkPrefixes;

        public void Render(HtmlRenderer renderer, string match, int index, string extra) => Links.Add(new EntityLink(match, index));
    }

    private static string PerformRender(MarkdownString? markdownString, ILinkRenderer? linkRenderer,
        Func<string, MarkdownPipeline, MarkdownParserContext, string> renderMethod)
    {
        if (markdownString?.Value is not { } contents)
        {
            return "";
        }

        var context = new MarkdownParserContext();

        context.Properties.Add(nameof(ILinkRenderer), linkRenderer ?? DoNothingLinkRenderer.Instance);

        return renderMethod(contents, markdownPipeline, context);

    }
}
