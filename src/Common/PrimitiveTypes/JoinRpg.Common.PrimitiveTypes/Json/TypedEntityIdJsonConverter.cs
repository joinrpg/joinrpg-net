using System.Text.Json;
using System.Text.Json.Serialization;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Сериализует типизированный Id одной строкой (тот же формат, что <see cref="object.ToString"/> и
/// <see cref="ISpanParsable{TSelf}"/>), вместо вложенного объекта.
/// Подключается генератором через <c>[JsonConverter]</c> на самом record-типе.
/// </summary>
public sealed class TypedEntityIdJsonConverter<T> : JsonConverter<T> where T : class, ISpanParsable<T>
{
    /// <summary>Читает строку и разбирает её через <see cref="ISpanParsable{TSelf}"/>; бросает <see cref="JsonException"/>, если токен не строка или не разбирается.</summary>
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected string value for {typeToConvert.Name}, got {reader.TokenType}.");
        }

        var value = reader.GetString();
        if (value != null && T.TryParse(value.AsSpan(), provider: null, out var result))
        {
            return result;
        }

        throw new JsonException($"Could not parse '{value}' as {typeToConvert.Name}.");
    }

    /// <summary>Пишет значение строкой через <see cref="object.ToString"/>.</summary>
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString());

    /// <summary>Читает ключ свойства JSON так же, как значение; бросает <see cref="JsonException"/>, если ключ не разбирается.</summary>
    public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        if (value != null && T.TryParse(value.AsSpan(), provider: null, out var result))
        {
            return result;
        }

        throw new JsonException($"Could not parse property name '{value}' as {typeToConvert.Name}.");
    }

    /// <summary>Пишет значение как ключ свойства через <see cref="object.ToString"/>; бросает <see cref="JsonException"/>, если он вернул <c>null</c>.</summary>
    public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WritePropertyName(value.ToString() ?? throw new JsonException($"{typeof(T).Name}.ToString() returned null."));
}
