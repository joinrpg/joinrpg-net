namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Разбор составных идентификаторов вида «123-45» или «1,2,3» с необязательными префиксами.</summary>
public static class IdentificationParseHelper
{
    /// <summary>
    /// Разбирает три целых числа, разделённых «-» или «,» (после <see cref="RemovePrefixes"/>). Возвращает <c>null</c>, если частей меньше трёх
    /// или какая-либо часть не парсится как <c>int</c>. Лишние разделители не отсекаются: весь хвост уходит в третью часть и парсится целиком
    /// (например, «1-2--3» даёт (1, 2, -3), а «1-2-3-4» — <c>null</c>).
    /// </summary>
    public static (int i1, int i2, int i3)? TryParse3(ReadOnlySpan<char> value, IFormatProvider? provider, params ReadOnlySpan<string> prefixes)
    {
        ReadOnlySpan<char> val = RemovePrefixes(value, prefixes);
        Span<Range> ranges = stackalloc Range[3];
        var count = SplitIdentifier(val, ranges);
        if (count == 3
           && int.TryParse(val[ranges[0]], provider, out var i1)
           && int.TryParse(val[ranges[1]], provider, out var i2)
           && int.TryParse(val[ranges[2]], provider, out var i3)
           )
        {
            return (i1, i2, i3);
        }

        return null;
    }

    /// <summary>
    /// Разбирает два целых числа, разделённых «-» или «,» (после <see cref="RemovePrefixes"/>). Возвращает <c>null</c>, если частей меньше двух
    /// или какая-либо часть не парсится как <c>int</c>. Лишние разделители не отсекаются: хвост уходит во вторую часть и парсится целиком
    /// (например, «1-2-3» — <c>null</c>, а «1-2--3» — <c>null</c>, так как «2--3» не число).
    /// </summary>
    public static (int i1, int i2)? TryParse2(ReadOnlySpan<char> value, IFormatProvider? provider, params ReadOnlySpan<string> prefixes)
    {
        ReadOnlySpan<char> val = RemovePrefixes(value, prefixes);
        Span<Range> ranges = stackalloc Range[2];
        var count = SplitIdentifier(val, ranges);
        if (count == 2
           && int.TryParse(val[ranges[0]], provider, out var i1)
           && int.TryParse(val[ranges[1]], provider, out var i2)
           )
        {
            return (i1, i2);
        }

        return null;
    }

    /// <summary>Разбирает положительное целое число после удаления префиксов; возвращает <c>null</c>, если строка не число или число не больше нуля.</summary>
    public static int? TryParse1(ReadOnlySpan<char> value, IFormatProvider? provider, params ReadOnlySpan<string> prefixes)
    {
        ReadOnlySpan<char> val = RemovePrefixes(value, prefixes);

        if (int.TryParse(val, provider, out var id) && id > 0)
        {
            return id;
        }

        return null;
    }

    /// <summary>Разбирает целое <c>long</c> после удаления префиксов; при <paramref name="allowNonPositive"/> = false отвергает значения не больше нуля.</summary>
    public static long? TryParse1Long(ReadOnlySpan<char> value, IFormatProvider? provider, bool allowNonPositive, params ReadOnlySpan<string> prefixes)
    {
        ReadOnlySpan<char> val = RemovePrefixes(value, prefixes);

        if (long.TryParse(val, provider, out var id) && (allowNonPositive || id > 0))
        {
            return id;
        }

        return null;
    }

    /// <summary>
    /// Обрезает пробелы, убирает первый подходящий префикс (только если за ним идёт «(» или конец строки),
    /// затем снимает по одной «(» в начале и «)» в конце; парность скобок не проверяется.
    /// </summary>
    public static ReadOnlySpan<char> RemovePrefixes(ReadOnlySpan<char> value, ReadOnlySpan<string> prefixes)
    {
        var val = value.Trim();
        foreach (var prefix in prefixes)
        {
            if (val.StartsWith(prefix))
            {
                var rest = val.Slice(prefix.Length);
                // Only strip prefix if followed by '(' or end of string (word boundary)
                if (rest.IsEmpty || rest[0] == '(')
                {
                    val = rest;
                    break;
                }
            }
        }
        if (!val.IsEmpty && val[0] == '(')
        {
            val = val.Slice(1);
        }
        if (!val.IsEmpty && val[val.Length - 1] == ')')
        {
            val = val.Slice(0, val.Length - 1);
        }

        return val;
    }

    /// <summary>
    /// Разбирает четыре целых числа, разделённых «-» или «,» (после <see cref="RemovePrefixes"/>). Возвращает <c>null</c>, если частей меньше четырёх
    /// или какая-либо часть не парсится как <c>int</c>. Лишние разделители не отсекаются: хвост уходит в четвёртую часть и парсится целиком
    /// (например, «1-2-3-4-5» — <c>null</c>, так как «4-5» не число).
    /// </summary>
    public static (int i1, int i2, int i3, int i4)? TryParse4(ReadOnlySpan<char> value, IFormatProvider? provider, params ReadOnlySpan<string> prefixes)
    {
        ReadOnlySpan<char> val = RemovePrefixes(value, prefixes);
        Span<Range> ranges = stackalloc Range[4];
        var count = SplitIdentifier(val, ranges);
        if (count == 4
           && int.TryParse(val[ranges[0]], provider, out var i1)
           && int.TryParse(val[ranges[1]], provider, out var i2)
           && int.TryParse(val[ranges[2]], provider, out var i3)
           && int.TryParse(val[ranges[3]], provider, out var i4)
           )
        {
            return (i1, i2, i3, i4);
        }

        return null;
    }

    /// <summary>
    /// Делит строку по «-» и «,» с обрезкой пробелов; записывает диапазоны в <paramref name="ranges"/> и возвращает их число.
    /// При переполнении буфера весь хвост попадает в последний диапазон, а возвращаемое число равно длине буфера
    /// (например, при буфере из трёх элементов «1-2--3» даёт «1», «2» и «-3»).
    /// </summary>
    public static int SplitIdentifier(ReadOnlySpan<char> val, Span<Range> ranges) => val.SplitAny(ranges, "-,", StringSplitOptions.TrimEntries);
}
