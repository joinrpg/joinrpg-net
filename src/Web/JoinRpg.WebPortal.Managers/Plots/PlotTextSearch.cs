namespace JoinRpg.WebPortal.Managers.Plots;

/// <summary>Слова запроса и фрагменты найденного для поиска по сюжетам (ADR035).</summary>
internal static class PlotTextSearch
{
    /// <summary>Сколько символов вокруг совпадения попадает во фрагмент.</summary>
    internal const int FragmentLength = 150;

    /// <summary>На сколько символов фрагмент можно удлинить с каждой стороны, чтобы не резать слово.</summary>
    private const int MaxWordTail = 30;

    /// <summary>Длина строки не меняется, поэтому позиции совпадений годятся и для исходного текста.</summary>
    public static string Normalize(string text) => text.Replace('ё', 'е').Replace('Ё', 'Е');

    /// <summary>Слова запроса без повторов.</summary>
    public static string[] SplitWords(string? query)
        => [.. Normalize(query ?? "")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Самое раннее из мест, где встретилось любое из слов; <c>null</c>, если нет ни одного.</summary>
    public static (int Start, int Length)? FindFirst(string text, IEnumerable<string> words)
    {
        var normalized = Normalize(text);
        return words
            .Select(word => (Start: normalized.IndexOf(word, StringComparison.OrdinalIgnoreCase), word.Length))
            .Where(match => match.Start >= 0)
            .OrderBy(match => match.Start)
            .Select(match => ((int, int)?)match)
            .FirstOrDefault();
    }

    /// <summary>
    /// Самое раннее место директивы с этим номером: <c>%персонаж12</c>, но не <c>%персонаж123</c>. Как и в
    /// разборе разметки, перед директивой — начало текста или пробел.
    /// </summary>
    public static (int Start, int Length)? FindDirective(string text, IEnumerable<string> directives, int id)
    {
        (int Start, int Length)? first = null;
        foreach (var directive in directives.Select(directive => $"{directive}{id}"))
        {
            for (var start = text.IndexOf(directive, StringComparison.OrdinalIgnoreCase);
                start >= 0;
                start = text.IndexOf(directive, start + 1, StringComparison.OrdinalIgnoreCase))
            {
                var end = start + directive.Length;
                var isWhole = (start == 0 || char.IsWhiteSpace(text[start - 1])) && (end == text.Length || !char.IsDigit(text[end]));
                if (isWhole)
                {
                    if (first is null || start < first.Value.Start)
                    {
                        first = (start, directive.Length);
                    }
                    break;
                }
            }
        }
        return first;
    }

    /// <summary>
    /// Кусок текста вокруг совпадения. Границы сдвигаются наружу до пробела: обрезанный
    /// <c>%персонаж123</c> стал бы ссылкой на другого персонажа.
    /// </summary>
    public static string GetFragment(string text, (int Start, int Length) match)
    {
        var padding = Math.Max(0, FragmentLength - match.Length) / 2;
        var from = Math.Max(0, match.Start - padding);
        var to = Math.Min(text.Length, match.Start + match.Length + padding);

        for (var i = 0; i < MaxWordTail && from > 0 && !char.IsWhiteSpace(text[from - 1]); i++)
        {
            from--;
        }
        for (var i = 0; i < MaxWordTail && to < text.Length && !char.IsWhiteSpace(text[to]); i++)
        {
            to++;
        }

        return (from > 0 ? "…" : "") + text[from..to].Trim() + (to < text.Length ? "…" : "");
    }
}
