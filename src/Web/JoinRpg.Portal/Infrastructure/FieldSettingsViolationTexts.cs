using JoinRpg.Domain;

namespace JoinRpg.Portal.Infrastructure;

/// <summary>
/// Тексты для пользователя о нарушении правил настроек поля — для отказа webapi (форма поля — Blazor-остров).
/// </summary>
internal static class FieldSettingsViolationTexts
{
    public static string GetText(FieldSettingsViolation violation) => violation switch
    {
        FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer => "Нельзя скрыть поле от игрока и одновременно разрешить редактирование поля.",
        FieldSettingsViolation.PrintedFieldHiddenFromPlayer => "Невозможно включить в распечатки поле, скрытое от игрока.",
        FieldSettingsViolation.PricedFieldHiddenFromPlayer => "Нельзя скрыть от игрока поле, влияющее на размер взноса.",
        FieldSettingsViolation.ClaimFieldValidForNpc => "Невозможно разрешить NPC поля, связанные с заявкой.",
        FieldSettingsViolation.PriceNotSupportedByFieldType => "Поле этого типа не поддерживает ввод цены.",
        FieldSettingsViolation.HeaderCannotBeMandatory => "Заголовок не может быть обязательным.",
        FieldSettingsViolation.NameFieldNotPublic => "Поле, привязанное к имени персонажа, должно быть публичным (видно всем): имена персонажей показываются всем посетителям сайта.",
        _ => throw new ArgumentOutOfRangeException(nameof(violation), violation, null),
    };

    /// <summary>
    /// Все нарушения одной строкой.
    /// </summary>
    public static string GetText(JoinRpgFieldSettingsViolationException exception)
        => string.Join(" ", exception.Violations.Select(GetText));
}
