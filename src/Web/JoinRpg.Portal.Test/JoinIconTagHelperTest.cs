using System.Text.Encodings.Web;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bunit;
using JoinRpg.Common.WebComponents;
using JoinRpg.Portal.TagHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace JoinRpg.Portal.Test;

/// <summary>
/// Тег-хелпер <c>&lt;join-icon&gt;</c> и компонент <c>JoinIcon</c> должны читаться экранным диктором
/// одинаково (стандарт 22 пакета WebComponents): атрибуты svg совпадают. Отличается только способ
/// показать подсказку — у компонента это <c>Tooltip</c>, у тег-хелпера вложенный <c>title</c>.
/// </summary>
public class JoinIconTagHelperTest
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("Не подтверждён", null)]
    [InlineData("Не подтверждён", SizeStyleEnum.Large)]
    public void SvgAttributes_MatchComponent(string? title, SizeStyleEnum? size)
    {
        using var ctx = new BunitContext();
        var componentSvg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Info)
            .Add(x => x.Size, size)
            .Add(x => x.Title, title)).Find("svg");

        var tagHelperSvg = RenderTagHelper(new JoinIconTagHelper { Icon = JoinIconType.Info, Size = size, Title = title });

        DescribeAttributes(tagHelperSvg).ShouldBe(DescribeAttributes(componentSvg));
    }

    /// <summary>
    /// Сайт в подкаталоге (<c>PathBase</c>): спрайт берётся от базового пути, а не от корня домена (#5974).
    /// </summary>
    [Fact]
    public void SiteWithPathBase_SpriteIsUnderBasePath()
    {
        var svg = RenderTagHelper(new JoinIconTagHelper { Icon = JoinIconType.Info }, pathBase: "/app");

        svg.QuerySelector("use").ShouldNotBeNull().GetAttribute("href").ShouldNotBeNull()
            .ShouldStartWith("/app/_content/JoinRpg.Common.WebComponents/icons/");
    }

    private static IElement RenderTagHelper(JoinIconTagHelper tagHelper, string pathBase = "")
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.PathBase = pathBase;
        tagHelper.ViewContext = new ViewContext { HttpContext = httpContext };

        var context = new TagHelperContext([], new Dictionary<object, object>(), "test");
        var output = new TagHelperOutput(
            "join-icon",
            [],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        tagHelper.Process(context, output);

        using var writer = new StringWriter();
        output.WriteTo(writer, HtmlEncoder.Default);
        return new HtmlParser().ParseDocument(writer.ToString()).QuerySelector("svg").ShouldNotBeNull();
    }

    private static string[] DescribeAttributes(IElement element)
        => [.. element.Attributes.Select(a => $"{a.Name}={a.Value}").Order()];
}
