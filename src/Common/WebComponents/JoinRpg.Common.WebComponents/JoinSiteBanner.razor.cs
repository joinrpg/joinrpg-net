using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Глобальное объявление над содержимым страницы. Текст — простой, без разметки:
/// Blazor его экранирует, так что конфиг не может внедрить HTML. Адреса http(s)://
/// превращаются в ссылки. В отличие от <see cref="JoinAlert"/>, принимает строку из конфига, а не разметку,
/// и с пустым текстом не выводит ничего.
/// </summary>
/// <remarks>Режим: статический.</remarks>
[RenderCategory(RenderCategory.Static)]
public partial class JoinSiteBanner
{
    /// <summary>
    /// Текст объявления. Пустой или из одних пробелов — ничего не выводится.
    /// </summary>
    [Parameter] public string? Text { get; set; }

    /// <summary>
    /// Прочие HTML-атрибуты (<c>id</c>, <c>data-*</c>, <c>aria-*</c>…) — выводятся на корневой элемент.
    /// Переданный <c>class</c> дописывается к собственному классу компонента.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private IEnumerable<KeyValuePair<string, object>>? OtherAttributes
        => AdditionalAttributes?.Where(attribute => !IsClass(attribute.Key));

    private string RootClass
    {
        get
        {
            var extra = AdditionalAttributes?.FirstOrDefault(attribute => IsClass(attribute.Key)).Value?.ToString();
            return string.IsNullOrWhiteSpace(extra) ? "join-site-banner" : $"join-site-banner {extra}";
        }
    }

    private static bool IsClass(string name) => string.Equals(name, "class", StringComparison.OrdinalIgnoreCase);

    // Знаки, которыми в тексте обычно заканчивается предложение или скобка после адреса, —
    // в ссылку их не включаем.
    private const string TrailingPunctuation = ".,;:!?)»\"'";

    /// <summary>
    /// Режет текст на куски: слово, в котором есть http:// или https:// и которое разбирается как
    /// абсолютный адрес, становится ссылкой (с этого места до конца слова), остальное — текстом.
    /// </summary>
    private static IEnumerable<(string Text, Uri? Link)> SplitLinks(string text)
    {
        var plainStart = 0;
        var position = 0;
        while (position < text.Length)
        {
            if (char.IsWhiteSpace(text[position]))
            {
                position++;
                continue;
            }

            var wordEnd = position;
            while (wordEnd < text.Length && !char.IsWhiteSpace(text[wordEnd]))
            {
                wordEnd++;
            }

            var linkStart = FindLinkStart(text, position, wordEnd);
            if (linkStart >= 0)
            {
                var linkEnd = wordEnd;
                while (linkEnd > linkStart && TrailingPunctuation.Contains(text[linkEnd - 1]))
                {
                    linkEnd--;
                }

                var candidate = text[linkStart..linkEnd];
                if (Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    && uri.Host.Length > 0)
                {
                    if (linkStart > plainStart)
                    {
                        yield return (text[plainStart..linkStart], null);
                    }
                    yield return (candidate, uri);
                    plainStart = linkEnd;
                }
            }

            position = wordEnd;
        }

        if (plainStart < text.Length)
        {
            yield return (text[plainStart..], null);
        }
    }

    // Адрес может стоять не в начале слова: «(https://joinrpg.ru)».
    private static int FindLinkStart(string text, int wordStart, int wordEnd)
    {
        var word = text.AsSpan(wordStart, wordEnd - wordStart);
        var https = word.IndexOf("https://", StringComparison.OrdinalIgnoreCase);
        var http = word.IndexOf("http://", StringComparison.OrdinalIgnoreCase);
        var index = (https, http) switch
        {
            ( < 0, < 0) => -1,
            ( < 0, _) => http,
            (_, < 0) => https,
            _ => Math.Min(https, http),
        };
        return index < 0 ? -1 : wordStart + index;
    }
}
