namespace JoinRpg.DomainTypes.ProjectMetadata;

/// <summary>
/// Ключ мастера для внешнего приложения: что мастеру можно в приложении игры, знает только оно само (ADR019, §4).
/// На права внутри JoinRpg не влияет. Регистр важен.
/// </summary>
[TypedStringValue(MaxLength = 100)]
public partial record MasterExternalKey(string Value)
{
    /// <summary>Сколько ключей может быть у одного мастера.</summary>
    public const int MaxKeysPerMaster = 50;

    /// <summary>
    /// Латиница, цифры и «_», «-», «.», «:». Кириллица запрещена намеренно: «с» и «c» на глаз не отличить,
    /// а приложение сравнивает ключи посимвольно.
    /// </summary>
    public static bool IsWellFormed(string value)
        => value.Length is >= MinLength and <= MaxLength && value.All(IsAllowed);

    /// <summary>
    /// Разбивает введённый мастером текст на ключи: разделители — переводы строк, пробелы и запятые, повторы убираются.
    /// Сами ключи не проверяет — для этого <see cref="IsWellFormed"/>.
    /// </summary>
    public static IReadOnlyList<string> SplitText(string? text)
        => [.. (text ?? "").Split([' ', '\t', '\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries).Distinct()];

    internal static string CustomValidateAndCanonicalize(string value)
        => value.All(IsAllowed)
            ? value
            : throw new ArgumentException("Master external key may contain only ASCII letters, digits and _-.:", nameof(value));

    private static bool IsAllowed(char ch) => char.IsAsciiLetterOrDigit(ch) || ch is '_' or '-' or '.' or ':';
}
