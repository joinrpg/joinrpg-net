using System.ComponentModel;
using System.Text.Json;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp;

/// <summary>Значение одного поля в параметрах <c>create_character</c> и <c>update_character_fields</c>.</summary>
public sealed class McpFieldValue
{
    [Description("Id поля — projectFieldId из get_project_overview")]
    public required int FieldId { get; init; }

    [Description(
        "Значение. Поле со списком — id варианта из valueList, несколько вариантов — id через запятую; " +
        "чекбокс — true или false; поле с пользователем — id пользователя; остальные — текст")]
    public required string Value { get; init; }
}

/// <summary>
/// Проверяет только то, что домен сделал бы молча и не так, как подтвердил мастер: пропущенное обязательное поле нового
/// персонажа, лишние настройки, подставленное вместо очищенного значение. Можно ли заполнить поле, решает домен.
/// </summary>
internal static class CharacterFieldsValidator
{
    private const string Header = "Header";
    private const string PinCode = "PinCode";
    private const string ScheduleAuthor = "ScheduleAuthorField";

    /// <summary>
    /// Сочетания настроек. Часть из них отклонил бы и домен, но сообщениями на английском и без имён параметров
    /// инструмента, а лишний <paramref name="slotName"/> и отрицательный <paramref name="slotLimit"/> он пропускает.
    /// </summary>
    public static void ValidateSettings(
        IEnumerable<ProjectFieldInfo> projectFields,
        CharacterTypeApi characterType,
        bool isHot,
        bool isAcceptingClaims,
        string? slotName,
        int? slotLimit)
    {
        var nameField = projectFields.FirstOrDefault(f => f.IsNameField);
        var isSlot = characterType == CharacterTypeApi.Slot;

        string?[] problems =
        [
            isHot && characterType == CharacterTypeApi.NonPlayer ? "NPC не может быть горячей ролью (isHot)" : null,
            isHot && !isAcceptingClaims ? "горячая роль (isHot) должна принимать заявки (isAcceptingClaims)" : null,
            slotName is not null && !isSlot ? "slotName задаётся только шаблону (Slot)" : null,
            slotLimit is not null && !isSlot ? "slotLimit задаётся только шаблону (Slot)" : null,
            slotLimit < 0 ? "slotLimit не может быть отрицательным; чтобы не ограничивать, не передавай его" : null,
            slotName is not null && isSlot && nameField is not null
                ? $"в проекте есть поле с именем персонажа: передай название шаблона не в slotName, а как "
                    + Describe(nameField, nameField.ProjectFieldId)
                : null,
        ];
        ThrowIfAny([.. problems.OfType<string>()]);
    }

    public static Dictionary<int, JsonElement> Validate(
        IEnumerable<ProjectFieldInfo> projectFields, CharacterTypeApi characterType, IReadOnlyCollection<McpFieldValue> values)
    {
        var fields = projectFields.ToDictionary(f => f.ProjectFieldId);
        var problems = FindProblems(fields, values);

        var missing = fields.Values
            .Where(f => IsRequired(f, characterType)
                && !values.Any(v => v.FieldId == f.ProjectFieldId && !IsBlank(f, v.Value)))
            .Select(f => Describe(f, f.ProjectFieldId))
            .ToList();
        if (missing.Count > 0)
        {
            problems.Add($"не заполнены обязательные поля: {string.Join(", ", missing)} — спроси значения у мастера");
        }

        ThrowIfAny(problems);

        // Пустое значение у нового персонажа — то же, что не переданное, а домен отказал бы из-за него по пин-коду.
        return values
            .Where(v => !IsBlank(fields[v.FieldId], v.Value))
            .ToDictionary(v => v.FieldId, v => JsonSerializer.SerializeToElement(v.Value));
    }

    /// <summary>
    /// Поля существующего персонажа. Здесь пустое значение очищает поле, а пропущенное обязательное — не ошибка:
    /// оно остаётся как было. Очистку обязательного поля и заполнение недоступного персонажу отклоняет домен.
    /// </summary>
    /// <param name="hasApprovedClaim">На персонажа принята заявка: на место пустого ведущего сайт поставит её игрока.</param>
    public static Dictionary<int, JsonElement> ValidateUpdate(
        IEnumerable<ProjectFieldInfo> projectFields,
        bool hasApprovedClaim,
        IReadOnlyCollection<McpFieldValue> values)
    {
        var fields = projectFields.ToDictionary(f => f.ProjectFieldId);
        var problems = FindProblems(fields, values);
        if (values.Count == 0)
        {
            problems.Add("не передано ни одного поля");
        }

        foreach (var value in values)
        {
            // Домен подставил бы вместо пустого прежнее имя, новый пин-код или игрока принятой заявки — не то, что
            // подтвердил мастер.
            if (fields.GetValueOrDefault(value.FieldId) is { } field
                && (field.IsNameField
                    || field.FieldType == PinCode
                    || (field.FieldType == ScheduleAuthor && hasApprovedClaim))
                && IsBlank(field, value.Value))
            {
                problems.Add($"{Describe(field, value.FieldId)}: это поле очистить нельзя, передай новое значение");
            }
        }

        ThrowIfAny(problems, "Поля персонажа не изменены");

        return values.ToDictionary(v => v.FieldId, v => JsonSerializer.SerializeToElement(v.Value));
    }

    /// <summary>У полей с id (варианты, пользователи) пустой и список из одних запятых.</summary>
    private static bool IsBlank(ProjectFieldInfo field, string value)
        => string.IsNullOrWhiteSpace(field.FieldType is "String" or "Text" ? value : value?.Replace(',', ' '));

    private static List<string> FindProblems(
        Dictionary<int, ProjectFieldInfo> fields, IReadOnlyCollection<McpFieldValue> values)
    {
        var problems = new List<string>();

        foreach (var group in values.GroupBy(v => v.FieldId))
        {
            var field = fields.GetValueOrDefault(group.Key);
            if (group.Count() > 1)
            {
                problems.Add($"{Describe(field, group.Key)} передано несколько раз");
            }

            if (field is null)
            {
                problems.Add($"{Describe(field, group.Key)}: такого поля нет в проекте, бери id из get_project_overview");
            }
        }

        return problems;
    }

    private static void ThrowIfAny(List<string> problems, string refusal = "Персонаж не создан")
    {
        if (problems.Count > 0)
        {
            throw new McpException($"{refusal}: {string.Join("; ", problems)}.");
        }
    }

    // Пин-код сайт генерирует сам. Поле с ограничением по группам не требуется: персонаж создаётся в корневой
    // группе, и доступно ли ему поле, заранее неизвестно.
    private static bool IsRequired(ProjectFieldInfo field, CharacterTypeApi characterType)
        => field.MandatoryStatus == FieldMandatoryStatusApi.Required
            && field.IsActive
            && field.BoundTo == FieldBoundToApi.Character
            && field.FieldType is not (PinCode or Header)
            && field.ShowForGroupIds.Count == 0
            && (field.ValidForNpc || characterType != CharacterTypeApi.NonPlayer);

    private static string Describe(ProjectFieldInfo? field, int fieldId)
        => field is null ? $"поле {fieldId}" : $"поле «{field.FieldName}» ({fieldId})";
}
