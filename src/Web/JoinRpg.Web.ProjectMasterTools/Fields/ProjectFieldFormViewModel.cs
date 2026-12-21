using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using JoinRpg.Web.ProjectCommon.Fields;

namespace JoinRpg.Web.ProjectMasterTools.Fields;

/// <summary>
/// Форма создания и правки поля проекта. Режим задаёт <see cref="FieldId"/>: <c>null</c> — создание.
/// </summary>
/// <remarks>
/// Перекрёстные правила здесь — удобство формы: окончательно их проверяет сервис
/// (<c>FieldSettingsRules</c>), webapi в обход формы их не обойдёт.
/// Список значений поля сюда не входит — его правит отдельный остров <see cref="FieldValuesListControl"/>.
/// </remarks>
public class ProjectFieldFormViewModel : IValidatableObject
{
    public required ProjectIdentification ProjectId { get; init; }

    /// <summary>Поле, которое правим; <c>null</c> — создаём новое.</summary>
    public ProjectFieldIdentification? FieldId { get; init; }

    [JsonIgnore]
    public bool IsCreating => FieldId is null;

    [Display(Name = "Название поля")]
    [Required(ErrorMessage = "Укажите название поля")]
    public string Name { get; set; } = "";

    /// <summary>Задаётся только при создании, при правке — для показа.</summary>
    [Display(Name = "Тип поля")]
    public ProjectFieldViewType FieldViewType { get; set; }

    /// <summary>Задаётся только при создании, при правке — для показа.</summary>
    [Display(Name = "Привязано к")]
    public FieldBoundToViewModel FieldBoundTo { get; set; }

    [Display(Name = "Обязательное?")]
    public MandatoryStatusViewType MandatoryStatus { get; set; }

    [Display(Name = "Кому видно")]
    // Число вне перечисления из запроса в обход формы — ошибка валидации, а не молчаливое «видно игроку»
    [EnumDataType(typeof(FieldVisibilityViewModel), ErrorMessage = "Неизвестная видимость поля")]
    public FieldVisibilityViewModel Visibility { get; set; }

    [JsonIgnore]
    public bool IsPublic => Visibility == FieldVisibilityViewModel.Public;

    [JsonIgnore]
    public bool CanPlayerView => Visibility != FieldVisibilityViewModel.MasterOnly;

    [Display(
        Name = "Игрок может менять",
        Description = "Для полей типа выбор/мультивыбор можно запретить выставление каждого значения в отдельности в свойствах значения")]
    public bool CanPlayerEdit { get; set; }

    [Display(Name = "Показывать даже при непринятой заявке")]
    public bool ShowForUnApprovedClaim { get; set; } = true;

    [Display(Name = "Описание")]
    public string DescriptionEditable { get; set; } = "";

    [Display(Name = "Описание (только для мастеров)")]
    public string MasterDescriptionEditable { get; set; } = "";

    [Display(Name = "Показывать только для групп", Description = "Если оставить пустым, будет показываться всегда")]
    public CharacterGroupIdentification[] ShowForGroups { get; set; } = [];

    [Display(Name = "Доступно NPC", Description = "Доступно для персонажей-NPC")]
    public bool ValidForNpc { get; set; }

    /// <summary>
    /// Только при правке. При создании не показывается: поле персонажа, видное игроку, попадает
    /// в распечатки само (так было и в прежней форме).
    /// </summary>
    [Display(Name = "Включать в распечатки")]
    public bool IncludeInPrint { get; set; } = true;

    /// <summary>Только при правке и только для типов с ценой на самом поле; при создании — 0.</summary>
    [Display(Name = "Цена", Description = "Цена будет добавлена ко взносу")]
    public int Price { get; set; }

    /// <summary>Только при правке; при создании не задаётся.</summary>
    [Display(Name = "Программный ID",
        Description = "Используется для передачи во внешние ИТ-системы игры, если они есть. Значение определяется программистами внешней системы. Игнорируйте это поле, если у вас на игре нет никакой ИТ-системы")]
    public string ProgrammaticValue { get; set; } = "";

    /// <summary>Поле привязано к имени персонажа. Только для показа и проверки формы (#965).</summary>
    public bool IsNameField { get; init; }

    /// <summary>Поле активно (не в архиве). Только для показа.</summary>
    public bool IsActive { get; init; } = true;

    /// <summary>
    /// У какого-то значения поля (в том числе неактивного) цена не ноль. Только для проверки правила о взносе.
    /// </summary>
    public bool HasPricedVariants { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CanPlayerEdit && !CanPlayerView)
        {
            yield return new ValidationResult("Нельзя скрыть поле от игрока и одновременно разрешить редактирование поля.",
                [nameof(Visibility), nameof(CanPlayerEdit)]);
        }
        if (FieldViewType == ProjectFieldViewType.Header && MandatoryStatus != MandatoryStatusViewType.Optional)
        {
            yield return new ValidationResult("Заголовок не может быть обязательным.",
                [nameof(MandatoryStatus)]);
        }

        var rules = IsCreating ? ValidateCreating() : ValidateEditing();
        foreach (var result in rules)
        {
            yield return result;
        }
    }

    private IEnumerable<ValidationResult> ValidateCreating()
    {
        if (FieldBoundTo == FieldBoundToViewModel.Claim && ValidForNpc)
        {
            yield return new ValidationResult("Невозможно разрешить NPC поля, связанные с заявкой.",
                [nameof(FieldBoundTo), nameof(ValidForNpc)]);
        }
    }

    private IEnumerable<ValidationResult> ValidateEditing()
    {
        // Сервер разрешает править старое непубличное поле-имя, если публичность не меняется,
        // но из интерфейса намеренно требуем сразу сделать его публичным — так данные лечатся,
        // а мастер видит требование, а не молчаливое расхождение настроек (#965).
        if (IsNameField && !IsPublic)
        {
            yield return new ValidationResult(
                "Поле, привязанное к имени персонажа, должно быть публичным (видно всем): имена персонажей показываются всем посетителям сайта.",
                [nameof(Visibility)]);
        }
        if (!CanPlayerView && IncludeInPrint)
        {
            yield return new ValidationResult("Невозможно включить в распечатки поле, скрытое от игрока.",
                [nameof(Visibility), nameof(IncludeInPrint)]);
        }
        if (!CanPlayerView && FieldViewType.SupportsPricing() && (HasPricedVariants || Price != 0))
        {
            yield return new ValidationResult("Нельзя скрыть от игрока поле, влияющее на размер взноса.",
                [nameof(Visibility)]);
        }
        if (Price != 0 && !FieldViewType.SupportsPricingOnField())
        {
            // Без привязки к Price: у такого типа строки «Цена» на форме нет, и ошибка под ней не была бы видна
            yield return new ValidationResult("Поле этого типа не поддерживает ввод цены.");
        }
    }
}
