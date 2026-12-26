using System.ComponentModel;
using System.Globalization;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Разбирает типизированный Id из строки тем же <see cref="ISpanParsable{TSelf}"/>, что и
/// <see cref="TypedEntityIdJsonConverter{T}"/>. Нужен тем, кто ищет <see cref="TypeConverter"/>, а не
/// <see cref="IParsable{TSelf}"/>, — прежде всего биндеру конфигурации, чтобы в опциях можно было хранить Id.
/// Подключается генератором через <c>[TypeConverter]</c> на самом record-типе.
/// В отличие от JSON-конвертера, пустую строку или строку из пробелов превращает в <c>null</c> («не задано»).
/// </summary>
public sealed class TypedEntityIdTypeConverter<T> : TypeConverter where T : class, ISpanParsable<T>
{
    /// <summary>Поддерживает преобразование из строки и из того, что поддерживает базовый конвертер.</summary>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <summary>Разбирает строку; пустая или из пробелов даёт <c>null</c>, нераспознанная строка — <see cref="FormatException"/>.</summary>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value)
    {
        if (value is not string text)
        {
            return base.ConvertFrom(context, culture, value);
        }
        // Пустое значение в конфигурации ("Project": "" или пустая env-переменная) — это «не задано»,
        // как у NullableConverter для long?, а не ошибка формата. Обязательность — дело валидации опций.
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        return T.TryParse(text.AsSpan(), culture, out var result)
            ? result
            : throw new FormatException($"Could not parse '{text}' as {typeof(T).Name}.");
    }
}
