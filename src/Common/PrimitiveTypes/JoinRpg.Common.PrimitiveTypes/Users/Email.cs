namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Адрес электронной почты пользователя.</summary>
/// <param name="Value">Адрес почты. Конструктор значение не проверяет и не обрезает; проверка «@» выполняется только при разборе из строки (приведение, <c>FromOptional</c>, <c>Parse</c>/<c>TryParse</c>). Строгая проверка — <see cref="IsWellFormed"/>.</param>
[TypedStringValue]
public partial record Email(string Value)
{
    internal static string CustomValidateAndCanonicalize(string value)
    {
        // Намеренно лояльно: в базе уже лежат адреса, которые не проходят IsWellFormed,
        // и чтение таких пользователей не должно падать. Строгая проверка — на вводе.
        if (!value.Contains('@'))
        {
            throw new ArgumentException("Incorrect email", nameof(value));
        }
        return value;
    }
    /// <summary>Локальная часть адреса: всё до первого «@» (вся строка, если «@» нет).</summary>
    public string UserPart => string.Join("", Value.TakeWhile(ch => ch != '@'));

    private const int MaxAddressLength = 254;
    private const int MaxLocalPartLength = 64;
    private const int MaxDomainLabelLength = 63;

    /// <summary>
    /// Строгая проверка адреса перед сохранением: такой адрес примет почтовый сервис (Postbox/SES).
    /// Local-part — dot-atom по RFC 5322 §3.2.3 из ASCII: точка не первая, не последняя и не две подряд.
    /// Домен — ASCII-метки из букв, цифр и дефиса через точку, меток не меньше двух.
    /// </summary>
    /// <remarks>
    /// В отличие от <c>EmailAddressAttribute</c>, отвергает, например, <c>user.@example.com</c>.
    /// Пробелы по краям не обрезает: нормализация — дело вызывающего.
    /// Адреса в кавычках, IP-литералы и Unicode-домены не поддерживаются.
    /// </remarks>
    public static bool IsWellFormed(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxAddressLength)
        {
            return false;
        }

        var at = value.IndexOf('@');
        if (at < 0 || at != value.LastIndexOf('@'))
        {
            return false;
        }

        var localPart = value.AsSpan(0, at);
        var domain = value.AsSpan(at + 1);
        return localPart.Length <= MaxLocalPartLength
            && IsDotAtom(localPart)
            && IsDomain(domain);
    }

    private static bool IsDotAtom(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty || value[0] == '.' || value[^1] == '.')
        {
            return false;
        }
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '.')
            {
                if (value[i - 1] == '.')
                {
                    return false;
                }
            }
            else if (!IsAtomText(ch))
            {
                return false;
            }
        }
        return true;
    }

    // atext из RFC 5322 §3.2.3
    private static bool IsAtomText(char ch) => char.IsAsciiLetterOrDigit(ch) || "!#$%&'*+-/=?^_`{|}~".Contains(ch);

    private static bool IsDomain(ReadOnlySpan<char> domain)
    {
        var labels = 0;
        foreach (var range in domain.Split('.'))
        {
            if (!IsDomainLabel(domain[range]))
            {
                return false;
            }
            labels++;
        }
        return labels >= 2;
    }

    private static bool IsDomainLabel(ReadOnlySpan<char> label)
    {
        if (label.IsEmpty || label.Length > MaxDomainLabelLength || label[0] == '-' || label[^1] == '-')
        {
            return false;
        }
        foreach (var ch in label)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch != '-')
            {
                return false;
            }
        }
        return true;
    }
}
