namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Field metadata description
/// </summary>
public class ProjectFieldInfo
{
    /// <summary>
    /// Name
    /// </summary>
    public required string FieldName { get; set; }

    /// <summary>
    /// Id
    /// </summary>
    public int ProjectFieldId { get; set; }

    /// <summary>
    /// Is active or deleted. Note that deleted fields still can have values
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Field type string
    /// </summary>
    public required string FieldType { get; set; }

    /// <summary>
    /// Variants. Null if field type does not support variants (e.g. text fields).
    /// </summary>
    public IEnumerable<ProjectFieldVariant>? ValueList { get; set; }

    /// <summary>
    /// Programmatic Value. Ignored by Joinrpg, to use by external system
    /// </summary>
    public string? ProgrammaticValue { get; set; }

    /// <summary>
    /// Спецгруппа персонажей, в которую попадает персонаж при заполнении этого поля
    /// (см. <see cref="ProjectOverviewGroup"/>). Null, если у поля нет спецгруппы.
    /// </summary>
    public int? SpecialGroupId { get; set; }

    /// <summary>
    /// Поле — имя персонажа. Имя персонажа при создании задаётся только через значение этого поля.
    /// В проекте не больше одного такого поля, может не быть ни одного.
    /// </summary>
    public bool IsNameField { get; set; }

    /// <summary>
    /// Поле — описание персонажа. В проекте не больше одного такого поля, может не быть ни одного.
    /// </summary>
    public bool IsDescriptionField { get; set; }

    /// <summary>
    /// К чему привязано поле: к персонажу или к заявке. Поле заявки можно заполнить, только когда на персонажа
    /// принята заявка, иначе (в том числе при создании персонажа) ответ 400.
    /// </summary>
    public FieldBoundToApi BoundTo { get; set; }

    /// <summary>
    /// Обязательность заполнения. Действует только там, где поле доступно: поле активно
    /// (<see cref="IsActive"/>), подходит персонажу по <see cref="ValidForNpc"/> и <see cref="ShowForGroupIds"/>.
    /// При создании персонажа через API обязательны только поля персонажа (<see cref="BoundTo"/>),
    /// а поля с ограничением по группам не обязательны: групп у нового персонажа ещё нет.
    /// </summary>
    public FieldMandatoryStatusApi MandatoryStatus { get; set; }

    /// <summary>
    /// Кому видно значение поля
    /// </summary>
    public FieldVisibilityApi Visibility { get; set; }

    /// <summary>
    /// Кто может менять значение поля. <see cref="CanPlayerEdit"/> и <see cref="ShowOnUnApprovedClaims"/>
    /// вычисляются из этой настройки и оставлены для совместимости.
    /// </summary>
    public FieldEditAccessApi EditAccess { get; set; }

    /// <summary>
    /// Может ли игрок сам менять значение поля хотя бы после принятия заявки: <see cref="EditAccess"/> —
    /// <see cref="FieldEditAccessApi.PlayerAfterApproval"/> или <see cref="FieldEditAccessApi.Player"/>
    /// </summary>
    public bool CanPlayerEdit { get; set; }

    /// <summary>
    /// Может ли игрок видеть и заполнять поле до принятия заявки: <see cref="EditAccess"/> —
    /// <see cref="FieldEditAccessApi.Player"/>. Поле заявки, видимое игроку
    /// (<see cref="Visibility"/>), автор заявки видит независимо от этого флага.
    /// </summary>
    public bool ShowOnUnApprovedClaims { get; set; }

    /// <summary>
    /// Доступно ли поле у внеигровых персонажей (NPC). Для полей заявки всегда false:
    /// у NPC нет заявок.
    /// </summary>
    public bool ValidForNpc { get; set; }

    /// <summary>
    /// Идентификаторы групп персонажей, в которых доступно поле: персонаж должен входить в одну из них
    /// напрямую или через подгруппы. Пусто — поле доступно во всех группах.
    /// Среди них могут быть удалённые группы; сопоставлять удобнее с группами персонажа
    /// (<see cref="CharacterInfo"/>), а не со списком активных групп проекта.
    /// </summary>
    public IReadOnlyCollection<int> ShowForGroupIds { get; set; } = [];
}
