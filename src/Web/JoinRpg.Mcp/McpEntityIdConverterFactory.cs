using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using JoinRpg.Common.PrimitiveTypes;
using ModelContextProtocol;

namespace JoinRpg.Mcp;

/// <summary>
/// Id в MCP — строка ровно в том виде, который даёт <c>ToString()</c>: <c>ClaimId(1-2)</c> (ADR036 §2).
/// </summary>
/// <remarks>
/// Конвертер из атрибута на самих типах мягкий: строку «1-2» он прочитает и как заявку, и как персонажа.
/// Конвертеры из настроек важнее атрибута на типе, поэтому на JSON сайта этот не влияет.
/// <c>null</c> сюда не попадает: для ссылочных типов его подставляет сам System.Text.Json. Его отклоняет
/// <see cref="McpAuthContext"/>.
/// </remarks>
internal sealed class McpEntityIdConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => McpEntityIdFormat.IsEntityId(typeToConvert);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        => (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert))!;

    private sealed class Converter<TId> : JsonConverter<TId> where TId : class, ITypedEntityId<TId>
    {
        public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var element = document.RootElement;

            if (element.ValueKind == JsonValueKind.String && TId.TryParseExact(element.GetString(), out var id))
            {
                return id;
            }

            // Именно McpException: текст JsonException SDK модели не показывает.
            throw new McpException(
                $"Ожидается id вида {McpEntityIdFormat.GetExample(typeof(TId))} строкой, получено {McpEntityIdFormat.Shorten(element.GetRawText())}. "
                + "Id бери из ответов других инструментов, целиком и без изменений.");
        }

        public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.ToString());
    }
}

/// <summary>Внешний вид id в MCP — для схемы и сообщений об ошибках.</summary>
internal static class McpEntityIdFormat
{
    public static bool IsEntityId(Type type)
        => type.GetInterfaces().Any(i => i.IsGenericType
            && i.GetGenericTypeDefinition() == typeof(ITypedEntityId<>)
            && i.GetGenericArguments()[0] == type);

    public static string GetPattern(Type idType)
        => (string)typeof(McpEntityIdFormat)
            .GetMethod(nameof(GetPatternOf), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(idType)
            .Invoke(null, null)!;

    /// <summary>Пример id: <c>ClaimId(1-2)</c>. Собирается из шаблона: префикс и столько чисел, сколько в нём групп цифр.</summary>
    public static string GetExample(Type idType)
    {
        var pattern = GetPattern(idType);
        var prefix = pattern[1..pattern.IndexOf(@"\(", StringComparison.Ordinal)];
        var numbersCount = pattern.Split("[0-9]").Length - 1;
        return $"{prefix}({string.Join('-', Enumerable.Range(1, numbersCount))})";
    }

    /// <summary>Чужая строка для текста ошибки: длинная заняла бы место в контексте модели.</summary>
    public static string Shorten(string value) => value.Length <= 100 ? value : value[..100] + "…";

    private static string GetPatternOf<TId>() where TId : class, ITypedEntityId<TId> => TId.ExactPattern;
}
