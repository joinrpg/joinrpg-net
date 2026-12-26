using JoinRpg.Common.WebComponents;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace JoinRpg.Portal.TagHelpers;

/// <summary>
/// Сообщение о загрузке на месте острова без пререндера, пока не запустился WebAssembly:
/// <c>&lt;island-loading message="Расходы загружаются…"&gt;остров&lt;/island-loading&gt;</c>.
/// </summary>
/// <remarks>
/// Остров с <c>RenderMode.WebAssembly</c> приходит с сервера HTML-комментарием, поэтому сообщение — единственный
/// элемент внутри обёртки. Как только остров отрисует хоть один элемент, сообщение прячет правило
/// <c>.island-loading</c> из site.css. Поэтому внутри не должно быть ничего, кроме островов без пререндера.
/// </remarks>
[HtmlTargetElement("island-loading")]
public class IslandLoadingTagHelper : TagHelper
{
    /// <summary>Текст сообщения: что именно загружается.</summary>
    [HtmlAttributeName("message")]
    public required string Message { get; set; }

    /// <summary>Контекст представления: нужен для отрисовки <see cref="JoinLoadingMessage"/>.</summary>
    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    /// <inheritdoc />
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "island-loading");

        var message = new ComponentTagHelper
        {
            ComponentType = typeof(JoinLoadingMessage),
            RenderMode = RenderMode.Static,
            ViewContext = ViewContext,
            Parameters = new Dictionary<string, object?>
            {
                [nameof(JoinLoadingMessage.Message)] = Message,
                ["class"] = "island-loading__message",
            },
        };
        var messageOutput = new TagHelperOutput(
            "component",
            [],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await message.ProcessAsync(context, messageOutput);
        _ = output.PreContent.AppendHtml(messageOutput.Content);
    }
}
