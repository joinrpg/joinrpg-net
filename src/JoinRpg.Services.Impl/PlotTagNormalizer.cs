using JoinRpg.Domain;

namespace JoinRpg.Services.Impl;

/// <summary>
/// Приводит теги, переданные списком, к тому виду, в котором их хранит форма сайта.
/// </summary>
internal static class PlotTagNormalizer
{
    /// <summary>Ограничение <see cref="DataModel.ProjectItemTag.TagName"/>.</summary>
    public const int MaxTagLength = 400;

    /// <exception cref="JoinValidationException">Тег пустой, слишком длинный или содержит недопустимые символы.</exception>
    public static IReadOnlyCollection<string> Normalize(IReadOnlyCollection<string> tags)
        => [.. tags.Select(NormalizeTag).Distinct()];

    private static string NormalizeTag(string? tag)
    {
        var name = (tag ?? "").Trim();
        if (name.StartsWith('#'))
        {
            name = name[1..];
        }
        name = name.ToLowerInvariant();

        if (name.Length > MaxTagLength)
        {
            //TODO[Localize]
            throw new JoinValidationException($"Тег «{name[..50]}…» слишком длинный: допустимо не больше {MaxTagLength} символов.");
        }

        // Форма сайта разбирает теги из строки: тег, который она прочитает иначе, испортился бы при сохранении на сайте.
        if (!$"#{name}".ExtractTagNames().SequenceEqual([name]))
        {
            //TODO[Localize]
            throw new JoinValidationException($"Недопустимый тег «{tag}»: в теге могут быть только буквы, цифры и знак подчёркивания.");
        }

        return name;
    }
}
