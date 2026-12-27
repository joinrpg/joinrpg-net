using System.Text.Json;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.WebPortal.Managers.Characters;

public static class FieldValueConverter
{
    /// <summary>
    /// То же, что <see cref="ConvertToStringValues(Dictionary{int, JsonElement})"/>, но с учётом типа поля: домен
    /// считает чекбокс включённым только при значении <see cref="FieldWithValue.CheckboxValueOn"/>, а любое другое
    /// молча сохраняет как «выключено». Поэтому <c>true</c> заменяется, а непонятное значение — ошибка.
    /// </summary>
    /// <exception cref="JoinRpgEntityNotFoundException">Поля нет в проекте.</exception>
    /// <exception cref="ArgumentException">Непонятное значение чекбокса.</exception>
    public static Dictionary<int, string?> ConvertToStringValues(ProjectInfo projectInfo, Dictionary<int, JsonElement> fieldValues)
    {
        var result = ConvertToStringValues(fieldValues);
        foreach (var (key, value) in result)
        {
            var field = projectInfo.GetFieldById(new ProjectFieldIdentification(projectInfo.ProjectId, key));
            if (field.Type == ProjectFieldType.Checkbox)
            {
                result[key] = ConvertCheckbox(field, value);
            }
        }
        return result;
    }

    /// <remarks>«on» принимается, потому что его же API отдаёт при чтении.</remarks>
    private static string? ConvertCheckbox(ProjectFieldInfo field, string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            "true" or FieldWithValue.CheckboxValueOn => FieldWithValue.CheckboxValueOn,
            null or "" or "false" => null,
            // Без paramName: текст уходит телом 400 клиенту внешнего API.
            _ => throw new ArgumentException($"Поле «{field.Name}» ({field.Id}): для чекбокса передайте true или false, а не «{value}»"),
        };

    public static Dictionary<int, string?> ConvertToStringValues(Dictionary<int, JsonElement> fieldValues)
    {
        var result = new Dictionary<int, string?>(fieldValues.Count);
        foreach (var (key, value) in fieldValues)
        {
            result[key] = ConvertElement(value);
        }
        return result;
    }

    private static string? ConvertElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Array => ConvertArray(element),
            JsonValueKind.Object => throw new ArgumentException("Object values are not supported"),
            _ => throw new ArgumentException($"Unsupported JSON value kind: {element.ValueKind}"),
        };
    }

    private static string ConvertArray(JsonElement element)
    {
        var items = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
            {
                throw new ArgumentException("Array elements must be primitive values");
            }
            var converted = ConvertElement(item);
            if (converted is not null)
            {
                items.Add(converted);
            }
        }
        return string.Join(",", items);
    }
}
