using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinIconTest
{
    [Fact]
    public void EveryIconTypeHasDefinition()
    {
        using var ctx = new BunitContext();
        foreach (var icon in Enum.GetValues<JoinIconType>())
        {
            var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, icon));
            cut.Markup.Trim().ShouldNotBeEmpty($"Иконка {icon} не отрисовалась");
        }
    }

    /// <summary>
    /// Способ отрисовки ровно один: svg со ссылкой на символ спрайта.
    /// </summary>
    [Theory]
    [InlineData(JoinIconType.Delete)]
    [InlineData(JoinIconType.MandatoryStar)]
    [InlineData(JoinIconType.Vk)]
    public void AnyIcon_RendersSvgUseOfSprite(JoinIconType icon)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, icon));

        cut.Markup.ShouldContain("<svg");
        cut.Markup.ShouldContain("join-icon");
        cut.Markup.ShouldContain("<use");
        cut.Markup.ShouldContain(JoinIconMarkup.BuildSpriteUrl("/"));
        cut.Markup.ShouldNotContain("<img");
    }

    [Fact]
    public void Icon_ReferencesItsOwnSymbol()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.Delete));
        cut.Markup.ShouldContain("#" + JoinIconDefinitions.Get(JoinIconType.Delete).IconName);
    }

    [Fact]
    public void IconWithOwnVariation_RendersItsColor()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.MandatoryStar));
        cut.Markup.ShouldContain("join-icon--danger");
        // Цвет задаёт CSS пакета, а не Bootstrap: классы text-* не нужны.
        cut.Markup.ShouldNotContain("text-danger");
    }

    [Fact]
    public void WithoutTitle_RendersNoTooltip()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.Info));
        cut.Markup.ShouldNotContain("join-tooltip");
    }

    [Fact]
    public void WithTitle_RendersTooltip()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Info)
            .Add(x => x.Title, "Подсказка"));
        cut.Markup.ShouldContain("join-tooltip");
        cut.Markup.ShouldContain("Подсказка");
    }

    [Fact]
    public void IconWithoutOwnVariation_RendersNoColorClass()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.Delete));
        cut.Markup.ShouldNotContain("join-icon--");
    }

    [Fact]
    public void WithoutSize_RendersNoFontSize()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.Delete));
        cut.Markup.ShouldNotContain("font-size");
    }

    [Fact]
    public void WithSize_RendersFontSize()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Delete)
            .Add(x => x.Size, SizeStyleEnum.Large));
        cut.Markup.ShouldContain("font-size");
    }

    [Fact]
    public void ExtraAttributesArePassedThrough()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Delete)
            .AddUnmatched("data-test", "value"));
        cut.Markup.ShouldContain("data-test=\"value\"");
    }

    /// <summary>
    /// Тег-хелпер MVC строит разметку тем же кодом, что и компонент — значит она должна совпадать.
    /// </summary>
    [Fact]
    public void TagHelperMarkup_MatchesComponentMarkup()
    {
        using var ctx = new BunitContext();
        foreach (var icon in Enum.GetValues<JoinIconType>())
        {
            var componentMarkup = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, icon)).Markup.Trim();
            var tagHelperMarkup = JoinIconMarkup.BuildHtml(icon, "/");
            NormalizeMarkup(tagHelperMarkup).ShouldBe(NormalizeMarkup(componentMarkup), $"Иконка {icon}");
        }
    }

    /// <summary>
    /// Атрибуты svg иконки с подсказкой у <see cref="JoinIconMarkup.BuildHtml"/> и компонента совпадают.
    /// Сам тег-хелпер сверяется с компонентом в <c>JoinRpg.Portal.Test.JoinIconTagHelperTest</c>.
    /// </summary>
    [Fact]
    public void WithTitle_BuildHtmlSvgAttributesMatchComponent()
    {
        using var ctx = new BunitContext();
        var componentSvg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Info)
            .Add(x => x.Size, SizeStyleEnum.Large)
            .Add(x => x.Title, "Не подтверждён")).Find("svg");
        var tagHelperSvg = new HtmlParser()
            .ParseDocument(JoinIconMarkup.BuildHtml(JoinIconType.Info, "/", SizeStyleEnum.Large, "Не подтверждён"))
            .QuerySelector("svg")
            .ShouldNotBeNull();

        DescribeAttributes(componentSvg).ShouldBe(DescribeAttributes(tagHelperSvg));
    }

    [Fact]
    public void WithTitle_IsImageNamedByTitle()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Info)
            .Add(x => x.Title, "Не подтверждён")).Find("svg");

        svg.HasAttribute("aria-hidden").ShouldBeFalse();
        svg.GetAttribute("role").ShouldBe("img");
        svg.GetAttribute("aria-label").ShouldBe("Не подтверждён");
    }

    [Fact]
    public void WithoutTitle_IsHiddenFromScreenReader()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.Info)).Find("svg");

        svg.GetAttribute("aria-hidden").ShouldBe("true");
        svg.HasAttribute("role").ShouldBeFalse();
        svg.HasAttribute("aria-label").ShouldBeFalse();
    }

    [Fact]
    public void PassedAriaLabel_WithoutTitle_NamesImage()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Info)
            .AddUnmatched("aria-label", "Внимание")).Find("svg");

        svg.HasAttribute("aria-hidden").ShouldBeFalse();
        svg.GetAttribute("role").ShouldBe("img");
        svg.GetAttribute("aria-label").ShouldBe("Внимание");
    }

    [Fact]
    public void PassedAriaHidden_WithTitle_IsKept()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Info)
            .Add(x => x.Title, "Не подтверждён")
            .AddUnmatched("aria-hidden", "true")).Find("svg");

        svg.GetAttribute("aria-hidden").ShouldBe("true");
    }

    [Fact]
    public void PassedClass_IsAppendedToOwn()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.MandatoryStar)
            .AddUnmatched("class", "extra")).Find("svg");

        svg.ClassList.ShouldBe(["join-icon", "join-icon--danger", "extra"], ignoreOrder: true);
    }

    [Fact]
    public void PassedStyle_IsAppendedToSize()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Delete)
            .Add(x => x.Size, SizeStyleEnum.Large)
            .AddUnmatched("style", "margin-right: 2px")).Find("svg");

        var style = svg.GetAttribute("style").ShouldNotBeNull();
        style.ShouldContain("font-size: 1.5em");
        style.ShouldContain("margin-right: 2px");
    }

    [Fact]
    public void PassedStyle_WithoutSize_IsKept()
    {
        using var ctx = new BunitContext();
        var svg = ctx.Render<JoinIcon>(p => p
            .Add(x => x.Icon, JoinIconType.Delete)
            .AddUnmatched("style", "margin-right: 2px")).Find("svg");

        svg.GetAttribute("style").ShouldBe("margin-right: 2px");
    }

    /// <summary>
    /// Сайт в подкаталоге (<c>PathBase</c>): спрайт берётся от базового адреса, а не от корня домена (#5974).
    /// </summary>
    [Fact]
    public void SiteWithPathBase_SpriteIsUnderBasePath()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton<NavigationManager>(new PathBaseNavigationManager("http://localhost/app/"));

        var href = ctx.Render<JoinIcon>(p => p.Add(x => x.Icon, JoinIconType.Delete))
            .Find("use").GetAttribute("href").ShouldNotBeNull();

        href.ShouldStartWith("/app/_content/JoinRpg.Common.WebComponents/icons/");
    }

    [Theory]
    [InlineData("", "/_content/")]
    [InlineData("/", "/_content/")]
    [InlineData("/app", "/app/_content/")]
    [InlineData("/app/", "/app/_content/")]
    public void BuildSpriteUrl_IsUnderBasePath(string basePath, string expectedPrefix)
        => JoinIconMarkup.BuildSpriteUrl(basePath).ShouldStartWith(expectedPrefix + "JoinRpg.Common.WebComponents/icons/");

    [Fact]
    public void BuildSpriteUrl_RelativeBasePath_Throws()
        => Should.Throw<ArgumentException>(() => JoinIconMarkup.BuildSpriteUrl("app"));

    private sealed class PathBaseNavigationManager : NavigationManager
    {
        public PathBaseNavigationManager(string baseUri) => Initialize(baseUri, baseUri);

        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }

    private static string[] DescribeAttributes(IElement element)
        => [.. element.Attributes.Select(a => $"{a.Name}={a.Value}").Order()];

    private static string NormalizeMarkup(string markup)
        => markup.Replace(" />", ">").Replace("/>", ">").Replace("\"", "'").Trim();
}
