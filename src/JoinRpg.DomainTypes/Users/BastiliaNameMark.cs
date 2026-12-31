using System.Globalization;

namespace JoinRpg.DomainTypes.Users;

/// <summary>
/// Знак клуба «Бастилия» перед отображаемым именем. Его носят только действующие члены клуба: им знак ставит сайт,
/// у остальных он убирается.
/// </summary>
public static class BastiliaNameMark
{
    /// <summary>Знак клуба: ⌗ (U+2317).</summary>
    public const char Mark = '\u2317';

    /// <summary>
    /// Приводит начало имени к правилу. Идемпотентно: все знаки в начале снимаются, и бастильцу ставится ровно один.
    /// Знаки в середине имени не трогаются.
    /// </summary>
    /// <returns>Имя для хранения; <c>null</c>, если от имени ничего не осталось.</returns>
    public static string? Apply(string? name, bool isBastiliaMember)
    {
        var bareName = RemoveLeadingMarks(name ?? "");
        if (bareName.Length == 0)
        {
            return null;
        }
        return isBastiliaMember ? Mark + bareName : bareName;
    }

    private static string RemoveLeadingMarks(string name)
    {
        var start = 0;
        while (start < name.Length && IsSkipped(name[start]))
        {
            start++;
        }
        return name[start..].TrimEnd();
    }

    // Невидимые символы (U+200B и подобные) — иначе за ними можно спрятать знак от снятия.
    private static bool IsSkipped(char c)
        => c is Mark or '#' || char.IsWhiteSpace(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format;
}
