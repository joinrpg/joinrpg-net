using System.ComponentModel;
using System.Text.Json;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp;

/// <summary>Значение одного поля в параметрах <c>create_character</c>.</summary>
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
/// Проверка полей нового персонажа строже, чем в x-game-api: там пропущенное обязательное поле и поле заявки
/// проходят молча, а модель о таком промахе не узнала бы и не сказала бы мастеру.
/// </summary>
internal static class CreateCharacterFields
{
    private const string Header = "Header";
    private const string PinCode = "PinCode";
    private const string Checkbox = "Checkbox";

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
        var problems = new List<string>();

        foreach (var group in values.GroupBy(v => v.FieldId))
        {
            var field = fields.GetValueOrDefault(group.Key);
            if (group.Count() > 1)
            {
                problems.Add($"{Describe(field, group.Key)} передано несколько раз");
            }

            if (GetRefusal(field, characterType) is { } refusal)
            {
                problems.Add($"{Describe(field, group.Key)}: {refusal}");
            }

            // Домен считает чекбокс выключенным при любом непонятном значении, и «да» молча сохранилось бы как «нет».
            if (field?.FieldType == Checkbox && group.Any(v => !bool.TryParse(v.Value, out _)))
            {
                problems.Add($"{Describe(field, group.Key)}: для чекбокса передай true или false");
            }
        }

        var missing = fields.Values
            .Where(f => IsRequired(f, characterType)
                && !values.Any(v => v.FieldId == f.ProjectFieldId && !string.IsNullOrWhiteSpace(v.Value)))
            .Select(f => Describe(f, f.ProjectFieldId))
            .ToList();
        if (missing.Count > 0)
        {
            problems.Add($"не заполнены обязательные поля: {string.Join(", ", missing)} — спроси значения у мастера");
        }

        ThrowIfAny(problems);

        // Пустое значение у нового персонажа — то же, что не переданное, а домен отказал бы из-за него по пин-коду.
        return values
            .Where(v => !string.IsNullOrWhiteSpace(v.Value))
            .ToDictionary(v => v.FieldId, v => JsonSerializer.SerializeToElement(v.Value));
    }

    private static void ThrowIfAny(List<string> problems)
    {
        if (problems.Count > 0)
        {
            throw new McpException($"Персонаж не создан: {string.Join("; ", problems)}.");
        }
    }

    private static string? GetRefusal(ProjectFieldInfo? field, CharacterTypeApi characterType) => field switch
    {
        null => "такого поля нет в проекте, бери id из get_project_overview",
        { IsActive: false } => "поле удалено",
        { FieldType: Header } => "это заголовок, значения у него не бывает",
        { BoundTo: FieldBoundToApi.Claim } => "это поле заявки, у персонажа его заполнить нельзя",
        { ValidForNpc: false } when characterType == CharacterTypeApi.NonPlayer => "поле недоступно для NPC",
        _ => null,
    };

    // Пин-код сайт генерирует сам. Поле с ограничением по группам не требуется: персонаж создаётся в корневой
    // группе, и доступно ли ему поле, заранее неизвестно.
    private static bool IsRequired(ProjectFieldInfo field, CharacterTypeApi characterType)
        => field.MandatoryStatus == FieldMandatoryStatusApi.Required
            && field.FieldType != PinCode
            && field.ShowForGroupIds.Count == 0
            && GetRefusal(field, characterType) is null;

    private static string Describe(ProjectFieldInfo? field, int fieldId)
        => field is null ? $"поле {fieldId}" : $"поле «{field.FieldName}» ({fieldId})";
}
