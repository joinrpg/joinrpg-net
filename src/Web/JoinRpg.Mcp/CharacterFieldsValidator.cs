using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp;

/// <summary>
/// Проверяет то, что домен сделал бы молча и не так, как подтвердил мастер: пропущенное обязательное поле нового
/// персонажа, лишние настройки, подставленное вместо очищенного значение, — и форму значений, которой домен не видит
/// (ADR036 §6). Можно ли заполнить поле, решает домен.
/// </summary>
internal static class CharacterFieldsValidator
{
    private const string Dropdown = "Dropdown";
    private const string Header = "Header";
    private const string PinCode = "PinCode";
    private const string ScheduleAuthor = "ScheduleAuthorField";

    /// <summary>
    /// Сочетания настроек. Часть из них отклонил бы и домен, но сообщениями на английском и без имён параметров
    /// инструмента, а лишний <paramref name="slotName"/> и отрицательный <paramref name="slotLimit"/> он пропускает.
    /// </summary>
    public static void ValidateSettings(
        ProjectIdentification projectId,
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
                    + Describe(nameField, GetId(projectId, nameField))
                : null,
        ];
        ThrowIfAny([.. problems.OfType<string>()]);
    }

    public static Dictionary<int, JsonElement> Validate(
        ProjectIdentification projectId,
        IEnumerable<ProjectFieldInfo> projectFields,
        CharacterTypeApi characterType,
        IReadOnlyCollection<McpFieldValue> values)
    {
        var fields = projectFields.ToDictionary(f => GetId(projectId, f));
        var problems = FindProblems(fields, values);

        var missing = fields
            .Where(f => IsRequired(f.Value, characterType)
                && !values.Any(v => v.FieldId == f.Key && !IsBlank(v)))
            .Select(f => Describe(f.Value, f.Key))
            .ToList();
        if (missing.Count > 0)
        {
            problems.Add($"не заполнены обязательные поля: {string.Join(", ", missing)} — спроси значения у мастера");
        }

        ThrowIfAny(problems);

        // Пустое значение у нового персонажа — то же, что не переданное, а домен отказал бы из-за него по пин-коду.
        return ToApi(values.Where(v => !IsBlank(v)));
    }

    /// <summary>
    /// Поля существующего персонажа. Здесь пустое значение очищает поле, а пропущенное обязательное — не ошибка:
    /// оно остаётся как было. Очистку обязательного поля и заполнение недоступного персонажу отклоняет домен.
    /// </summary>
    /// <param name="hasApprovedClaim">На персонажа принята заявка: на место пустого ведущего сайт поставит её игрока.</param>
    public static Dictionary<int, JsonElement> ValidateUpdate(
        ProjectIdentification projectId,
        IEnumerable<ProjectFieldInfo> projectFields,
        bool hasApprovedClaim,
        IReadOnlyCollection<McpFieldValue> values)
    {
        var fields = projectFields.ToDictionary(f => GetId(projectId, f));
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
                && IsBlank(value))
            {
                problems.Add($"{Describe(field, value.FieldId)}: это поле очистить нельзя, передай новое значение");
            }
        }

        ThrowIfAny(problems, "Поля персонажа не изменены");

        return ToApi(values);
    }

    private static ProjectFieldIdentification GetId(ProjectIdentification projectId, ProjectFieldInfo field)
        => new(projectId, field.ProjectFieldId);

    private static bool IsBlank(McpFieldValue value) => string.IsNullOrWhiteSpace(ToApi(value));

    /// <summary>Значения в том виде, в котором их принимает общий с x-game-api слой: id — числа через запятую.</summary>
    private static Dictionary<int, JsonElement> ToApi(IEnumerable<McpFieldValue> values)
        => values.ToDictionary(v => v.FieldId.ProjectFieldId, v => JsonSerializer.SerializeToElement(ToApi(v)));

    private static string ToApi(McpFieldValue value) => value switch
    {
        { VariantIds: { } variants } => string.Join(',', variants.Select(id => id.ProjectFieldVariantId)),
        // Значение с null до записи не дойдёт, но на пустоту его проверяют вместе с остальными.
        { UserIds: { } users } => string.Join(',', users.Select(id => id?.Value)),
        _ => value.Value ?? "",
    };

    private static List<string> FindProblems(
        Dictionary<ProjectFieldIdentification, ProjectFieldInfo> fields, IReadOnlyCollection<McpFieldValue> values)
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
                continue;
            }

            problems.AddRange(group.Select(value => FindShapeProblem(field, value)).OfType<string>()
                .Select(problem => $"{Describe(field, group.Key)}: {problem}"));
        }

        return problems;
    }

    private static string? FindShapeProblem(ProjectFieldInfo field, McpFieldValue value)
    {
        var kind = field.GetKind();
        McpFieldKind[] passed =
        [
            .. value.Value is null ? Array.Empty<McpFieldKind>() : [McpFieldKind.Plain],
            .. value.VariantIds is null ? Array.Empty<McpFieldKind>() : [McpFieldKind.Variants],
            .. value.UserIds is null ? Array.Empty<McpFieldKind>() : [McpFieldKind.Users],
        ];

        // null вместо остальных id отклоняет ещё проверка доступа, а у пользователя проекта нет.
        if (value.UserIds?.Any(id => id is null) == true)
        {
            return "в userIds есть null вместо id";
        }

        if (passed is not [var single] || single != kind)
        {
            var actual = passed.Length == 0 ? "не передано ничего" : $"передано {string.Join(", ", passed.Select(p => p.GetPropertyName()))}";
            return $"значение нужно передать в {kind.GetPropertyName()} и только в нём, а {actual}";
        }

        var alien = (value.VariantIds ?? []).Where(id => id.FieldId != value.FieldId).ToArray();
        if (alien.Length > 0)
        {
            return $"варианты другого поля: {string.Join<ProjectFieldVariantIdentification>(", ", alien)}, бери их из valueList этого поля в get_project_fields";
        }

        // Домен количество не проверяет: оба варианта записались бы, и персонаж попал бы в обе спецгруппы.
        return field.FieldType == Dropdown && value.VariantIds is { Count: > 1 } variants
            ? $"можно выбрать только один вариант, а передано {variants.Count}"
            : null;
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

    private static string Describe(ProjectFieldInfo? field, ProjectFieldIdentification fieldId)
        => field is null ? $"поле {fieldId}" : $"поле «{field.FieldName}» ({fieldId})";
}
