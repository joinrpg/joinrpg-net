using System.ComponentModel;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;
using JoinRpg.XGameApi.Contract;
using ProjectFieldInfo = JoinRpg.XGameApi.Contract.ProjectFieldInfo;

namespace JoinRpg.Mcp;

/// <summary>Значение одного поля в параметрах <c>create_character</c> и <c>update_character_fields</c>.</summary>
public sealed class McpFieldValue
{
    [Description("Id поля — projectFieldId из get_project_overview")]
    public required ProjectFieldIdentification FieldId { get; init; }

    [Description(
        "Значение поля, у которого нет вариантов и которое не ссылается на пользователя: текст или число, у чекбокса — true или false. " +
        "Пустая строка — пустое значение")]
    public string? Value { get; init; }

    [Description(
        "Только для поля со списком (у него есть variants в get_project_overview): id выбранных вариантов из valueList этого же поля в get_project_fields. У Dropdown — не больше одного. Пустой список — пустое значение")]
    public List<ProjectFieldVariantIdentification>? VariantIds { get; init; }

    [Description(
        "Только для поля с пользователем (fieldType = UserLink, MultiUserLink или ScheduleAuthorField). Пустой список — пустое значение")]
    public List<UserIdentification>? UserIds { get; init; }
}

/// <summary>
/// Значение поля в ответах. Заполнено одно из <see cref="Value"/>, <see cref="VariantIds"/> и
/// <see cref="UserIds"/> — по типу поля (ADR036 §6).
/// </summary>
public sealed class McpFieldValueInfo
{
    public required ProjectFieldIdentification ProjectFieldId { get; init; }

    public required string? Value { get; init; }

    public required ProjectFieldVariantIdentification[]? VariantIds { get; init; }

    public required UserIdentification[]? UserIds { get; init; }

    /// <summary>
    /// Значение для показа, у списка — названия вариантов. У полей с пользователем не заполнено: контракт
    /// x-game-api повторяет там числовые id.
    /// </summary>
    public required string? DisplayString { get; init; }

    internal static McpFieldValueInfo[] FromAll(
        ProjectIdentification projectId, IEnumerable<ProjectFieldInfo> projectFields, IEnumerable<FieldValue> values)
    {
        var kinds = projectFields.ToDictionary(field => field.ProjectFieldId, McpFieldKinds.GetKind);
        return [.. values.Select(value => From(
            new ProjectFieldIdentification(projectId, value.ProjectFieldId), kinds.GetValueOrDefault(value.ProjectFieldId), value))];
    }

    private static McpFieldValueInfo From(ProjectFieldIdentification fieldId, McpFieldKind kind, FieldValue value) => new()
    {
        ProjectFieldId = fieldId,
        Value = kind == McpFieldKind.Plain ? value.Value : null,
        VariantIds = kind == McpFieldKind.Variants
            ? NullIfEmpty((value.Value ?? "").ParseToIntList().Select(id => new ProjectFieldVariantIdentification(fieldId, id)))
            : null,
        UserIds = kind == McpFieldKind.Users ? NullIfEmpty(ParseUsers(value.Value ?? "")) : null,
        DisplayString = kind == McpFieldKind.Users ? null : value.DisplayString,
    };

    /// <summary>Терпимо к мусору в старых значениях — как показ поля на сайте.</summary>
    private static IEnumerable<UserIdentification> ParseUsers(string value)
    {
        foreach (var part in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (UserIdentification.TryParse(part, null, out var userId))
            {
                yield return userId;
            }
        }
    }

    private static T[]? NullIfEmpty<T>(IEnumerable<T> values) => values.ToArray() is { Length: > 0 } array ? array : null;
}

/// <summary>Какое свойство значения заполнено у поля.</summary>
internal enum McpFieldKind
{
    Plain,
    Variants,
    Users,
}

internal static class McpFieldKinds
{
    public static McpFieldKind GetKind(this ProjectFieldInfo field)
    {
        var type = Enum.Parse<ProjectFieldType>(field.FieldType);
        return type.HasValuesList() ? McpFieldKind.Variants
            : type.IsUserLink() ? McpFieldKind.Users
            : McpFieldKind.Plain;
    }

    /// <summary>Имя свойства в JSON — для ошибок.</summary>
    public static string GetPropertyName(this McpFieldKind kind) => kind switch
    {
        McpFieldKind.Plain => "value",
        McpFieldKind.Variants => "variantIds",
        McpFieldKind.Users => "userIds",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
