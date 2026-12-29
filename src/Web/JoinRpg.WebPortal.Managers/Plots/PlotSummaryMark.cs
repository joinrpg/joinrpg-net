namespace JoinRpg.WebPortal.Managers.Plots;

/// <summary>Пометка в кратком содержании, по которой видно, что его правила модель (ADR012 §6).</summary>
public static class PlotSummaryMark
{
    /// <summary>Константа — чтобы описание инструмента не разошлось с тем, что ставится на самом деле.</summary>
    public const string Text = "Обновлено с помощью ИИ-ассистента";

    /// <summary>
    /// Ставит пометку первой строкой, если текст изменился и её там ещё нет. Если текст прежний, возвращает
    /// <paramref name="current"/>: иначе сюжет считался бы изменённым. Пометка без текста — то же, что пустой текст.
    /// </summary>
    internal static string Apply(string summary, string? current)
    {
        var textAfterMark = GetTextAfterMark(summary);
        var text = textAfterMark ?? summary;

        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }

        // Сама пометка — не правка, есть она в одном из текстов или в обоих.
        if (current is not null && IsSameText(text, GetTextAfterMark(current) ?? current))
        {
            return current;
        }

        return textAfterMark is null ? $"{Text}\n\n{summary.Trim()}" : summary;
    }

    /// <summary>Форма сайта сохраняет переводы строк как CRLF, а модель может прислать LF: это не правка.</summary>
    private static bool IsSameText(string left, string right)
        => left.ReplaceLineEndings("\n").Trim() == right.ReplaceLineEndings("\n").Trim();

    /// <returns><c>null</c>, если первая непустая строка — не пометка.</returns>
    private static string? GetTextAfterMark(string summary)
    {
        var lines = summary.ReplaceLineEndings("\n").Trim().Split('\n', 2);
        return Normalize(lines[0]) == Normalize(Text) ? lines.ElementAtOrDefault(1) ?? "" : null;
    }

    /// <summary>Пометку могли переписать на сайте: выделить, процитировать, поставить точку.</summary>
    private static string Normalize(string line)
        => string.Concat(line.Where(symbol => !char.IsWhiteSpace(symbol)))
            .TrimStart('*', '_', '>')
            .TrimEnd('*', '_', '>', '.')
            .ToLowerInvariant();
}
