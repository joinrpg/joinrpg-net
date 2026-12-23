using System.Net;
using System.Reflection;
using System.Text;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Как отрисовать иконку: результат <see cref="JoinIconMarkup.Describe"/>.
/// </summary>
/// <param name="CssClass">Css-классы иконки, включая цвет.</param>
/// <param name="InlineStyle">Значение атрибута style или <c>null</c>.</param>
/// <param name="SymbolHref">Адрес символа в спрайте для вложенного тега <c>use</c>.</param>
public readonly record struct JoinIconHtml(
    string CssClass,
    string? InlineStyle,
    string SymbolHref);

/// <summary>
/// Атрибуты доступности иконки: результат <see cref="JoinIconMarkup.DescribeAccessibility"/>.
/// <c>null</c> — атрибут не выводится.
/// </summary>
/// <param name="Role">Значение атрибута role.</param>
/// <param name="AriaLabel">Значение атрибута aria-label — название иконки для экранного диктора.</param>
/// <param name="AriaHidden">Значение атрибута aria-hidden.</param>
public readonly record struct JoinIconAccessibility(
    string? Role,
    string? AriaLabel,
    string? AriaHidden);

/// <summary>
/// Разметка иконки, общая для Blazor-компонента <c>JoinIcon</c> и тег-хелпера MVC.
/// Иконка — это всегда <c>&lt;svg&gt;</c> со ссылкой на символ спрайта, других способов нет.
/// </summary>
/// <remarks>
/// Прикладной код должен использовать компонент <c>JoinIcon</c> (в .razor) или
/// тег-хелпер <c>&lt;join-icon /&gt;</c> (в .cshtml). Публичным этот класс сделан только
/// затем, чтобы тег-хелпер жил в JoinRpg.Portal (в RCL нельзя тянуть ASP.NET Core MVC)
/// и при этом не знал ничего про иконочный набор.
/// </remarks>
public static class JoinIconMarkup
{
    /// <summary>
    /// Адрес спрайта относительно корня сайта. Версия сборки в адресе — чтобы добавленная иконка
    /// не потерялась из-за закэшированного браузером старого спрайта.
    /// </summary>
    private static readonly string SpritePath =
        "_content/JoinRpg.Common.WebComponents/icons/join-icons.svg?v="
        + Uri.EscapeDataString(
            typeof(JoinIconMarkup).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
                ?.InformationalVersion
            ?? "0");

    /// <summary>
    /// Адрес спрайта с иконками для сайта с базовым путём <paramref name="basePath"/>.
    /// </summary>
    /// <remarks>
    /// Адрес абсолютный от корня домена, а не относительный: страница может не выставлять
    /// <c>&lt;base href&gt;</c>, и тогда относительный адрес
    /// считался бы от адреса самой страницы.
    /// </remarks>
    /// <param name="basePath">
    /// Путь сайта от корня домена (<c>PathBase</c>): <c>""</c> или <c>"/"</c> для сайта в корне,
    /// <c>"/app"</c> или <c>"/app/"</c> — для сайта в подкаталоге. В Blazor —
    /// путь из <c>NavigationManager.BaseUri</c>, в MVC — <c>HttpRequest.PathBase</c>.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="basePath"/> не пуст и не начинается с <c>/</c>.</exception>
    public static string BuildSpriteUrl(string basePath)
    {
        ArgumentNullException.ThrowIfNull(basePath);
        if (basePath.Length > 0 && basePath[0] != '/')
        {
            throw new ArgumentException(
                $"Базовый путь сайта должен начинаться с «/», а не «{basePath}».",
                nameof(basePath));
        }
        return basePath.TrimEnd('/') + "/" + SpritePath;
    }

    /// <summary>
    /// Как отрисовать иконку.
    /// </summary>
    /// <param name="icon">Иконка.</param>
    /// <param name="basePath">Путь сайта от корня домена, см. <see cref="BuildSpriteUrl"/>.</param>
    /// <param name="size">Размер иконки.</param>
    public static JoinIconHtml Describe(JoinIconType icon, string basePath, SizeStyleEnum? size = null)
    {
        var definition = JoinIconDefinitions.Get(icon);
        return new JoinIconHtml(
            CssClass: BuildCssClass(definition),
            InlineStyle: BuildSizeStyle(size),
            SymbolHref: BuildSpriteUrl(basePath) + "#" + definition.IconName);
    }

    private static string BuildCssClass(JoinIconDefinition definition)
    {
        // Цвет — часть смысла иконки, а не оформление на месте использования:
        // нужен другой цвет — заводите новое значение JoinIconType.
        // Цвета модификаторов — в join-icons.css, Bootstrap-классы text-* не нужны.
        return StyleModifiers.Build("join-icon", definition.Variation);
    }

    /// <summary>
    /// Значение атрибута style для заданного размера. <c>null</c> для размера по умолчанию.
    /// </summary>
    /// <remarks>
    /// Размер задаётся инлайном, а не через scoped css: та же разметка строится тег-хелпером,
    /// на который изоляция стилей Blazor не распространяется. Работает потому,
    /// что размеры самой иконки в join-icons.css заданы в em.
    /// </remarks>
    private static string? BuildSizeStyle(SizeStyleEnum? size) => size switch
    {
        null or SizeStyleEnum.Medium => null,
        SizeStyleEnum.Large => "font-size: 1.5em;",
        SizeStyleEnum.Small => "font-size: 0.85em;",
        SizeStyleEnum.ExtraSmall => "font-size: 0.75em;",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Некорректный размер иконки"),
    };

    /// <summary>
    /// Готовый html иконки. Используется в тестах; тег-хелпер строит разметку по <see cref="Describe"/>,
    /// чтобы не терять произвольные атрибуты, написанные на теге.
    /// </summary>
    /// <param name="icon">Иконка.</param>
    /// <param name="basePath">Путь сайта от корня домена, см. <see cref="BuildSpriteUrl"/>.</param>
    /// <param name="size">Размер иконки.</param>
    /// <param name="title">Всплывающая подсказка.</param>
    public static string BuildHtml(
        JoinIconType icon,
        string basePath,
        SizeStyleEnum? size = null,
        string? title = null)
    {
        var html = Describe(icon, basePath, size);

        var builder = new StringBuilder();
        builder.Append("<svg class=\"").Append(html.CssClass).Append('"');
        if (html.InlineStyle is not null)
        {
            builder.Append(" style=\"").Append(html.InlineStyle).Append('"');
        }
        builder.Append(BuildAccessibilityAttributes(title)).Append('>');
        builder.Append(BuildContent(html, title));
        builder.Append("</svg>");
        return builder.ToString();
    }

    /// <summary>
    /// Как иконку прочтёт экранный диктор. Без подсказки иконка декоративна и прячется от него,
    /// с подсказкой — становится картинкой, названием которой служит подсказка.
    /// </summary>
    /// <remarks>
    /// Название задаётся через <c>aria-label</c>, а не только вложенным тегом <c>title</c>: компонент
    /// показывает подсказку через <c>Tooltip</c>, и вложенный <c>title</c> дал бы вторую, браузерную.
    /// Тег-хелпер вдобавок выводит вложенный <c>title</c> — это его способ показать подсказку;
    /// при заданном <c>aria-label</c> он становится описанием с тем же текстом.
    /// </remarks>
    /// <param name="title">Всплывающая подсказка.</param>
    public static JoinIconAccessibility DescribeAccessibility(string? title)
        => string.IsNullOrWhiteSpace(title)
            ? new JoinIconAccessibility(Role: null, AriaLabel: null, AriaHidden: "true")
            : new JoinIconAccessibility(Role: "img", AriaLabel: title, AriaHidden: null);

    /// <summary>
    /// Атрибуты доступности строкой html: то же, что <see cref="DescribeAccessibility"/>, плюс <c>focusable="false"</c>.
    /// </summary>
    /// <param name="title">Всплывающая подсказка.</param>
    public static string BuildAccessibilityAttributes(string? title)
    {
        var accessibility = DescribeAccessibility(title);
        var builder = new StringBuilder();
        if (accessibility.Role is not null)
        {
            builder.Append(" role=\"").Append(accessibility.Role).Append('"');
        }
        if (accessibility.AriaLabel is not null)
        {
            builder.Append(" aria-label=\"").Append(WebUtility.HtmlEncode(accessibility.AriaLabel)).Append('"');
        }
        if (accessibility.AriaHidden is not null)
        {
            builder.Append(" aria-hidden=\"").Append(accessibility.AriaHidden).Append('"');
        }
        builder.Append(" focusable=\"false\"");
        return builder.ToString();
    }

    /// <summary>
    /// Содержимое тега svg: ссылка на символ спрайта и, если задана, подсказка.
    /// </summary>
    /// <remarks>
    /// Подсказка — вложенный тег <c>title</c>, а не атрибут: у svg атрибут title браузеры не показывают.
    /// </remarks>
    /// <param name="html">Описание иконки.</param>
    /// <param name="title">Всплывающая подсказка.</param>
    public static string BuildContent(JoinIconHtml html, string? title)
    {
        var titleTag = string.IsNullOrWhiteSpace(title)
            ? ""
            : "<title>" + WebUtility.HtmlEncode(title) + "</title>";
        return titleTag + "<use href=\"" + html.SymbolHref + "\"></use>";
    }
}
