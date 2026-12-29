namespace JoinRpg.Domain;

/// <summary>
/// Нарушение перекрёстных правил настроек поля проекта (см. <see cref="FieldSettingsRules"/>).
/// </summary>
public enum FieldSettingsViolation
{
    /// <summary>Игрок может менять поле, которого не видит.</summary>
    PlayerEditableFieldHiddenFromPlayer,
    /// <summary>В распечатки включено поле, скрытое от игрока.</summary>
    PrintedFieldHiddenFromPlayer,
    /// <summary>От игрока скрыто поле, влияющее на размер взноса.</summary>
    PricedFieldHiddenFromPlayer,
    /// <summary>Поле заявки доступно NPC — у NPC заявок не бывает.</summary>
    ClaimFieldValidForNpc,
    /// <summary>Цена задана полю, тип которого не поддерживает цену на самом поле.</summary>
    PriceNotSupportedByFieldType,
    /// <summary>Заголовок помечен обязательным — заполнять в нём нечего.</summary>
    HeaderCannotBeMandatory,
    /// <summary>
    /// Поле «только для чтения» обязательное или рекомендованное: незаполненное, оно держало бы регистрацию,
    /// а заполнить его некому (ADR037 §3).
    /// </summary>
    ReadOnlyFieldCannotBeMandatory,
    /// <summary>Поле-имя «только для чтения»: персонажа нельзя было бы назвать и переименовать (ADR037 §3).</summary>
    NameFieldCannotBeReadOnly,
}

/// <summary>
/// Перекрёстные правила настроек поля проекта, над доменным <see cref="ProjectFieldInfo"/>. Проверяет их
/// сервис при создании и правке поля (раньше — только MVC-форма), поэтому их не обойти через webapi.
/// Сервис проверяет поле в том виде, каким оно станет: текущее поле с настройками из запроса
/// (при создании — черновик из запроса), до изменения EF-сущности.
/// </summary>
/// <remarks>
/// <para>
/// Правила «публичное поле видно игроку» здесь нет: видимость задаётся
/// <see cref="ProjectFieldVisibility"/>, где такое сочетание невыразимо.
/// </para>
/// <para>
/// «Поле влияет на взнос» — это <see cref="ProjectFieldInfo.HasPrice"/>, по которому считается взнос.
/// Значения в нём учитываются все, включая неактивные: значение можно снова включить.
/// </para>
/// Правило «поле-имя должно быть публичным» сюда не входит: сервис намеренно запрещает только
/// снятие публичности с поля-имени, а старые непубличные поля-имена остаются редактируемыми (#965).
/// </remarks>
public static class FieldSettingsRules
{
    public static IReadOnlyList<FieldSettingsViolation> GetViolations(ProjectFieldInfo field)
    {
        List<FieldSettingsViolation> violations = [];
        if (!field.CanPlayerView)
        {
            if (field.EditAccess.CanPlayerEdit())
            {
                violations.Add(FieldSettingsViolation.PlayerEditableFieldHiddenFromPlayer);
            }
            if (field.IncludeInPrint)
            {
                violations.Add(FieldSettingsViolation.PrintedFieldHiddenFromPlayer);
            }
            if (field.HasPrice)
            {
                violations.Add(FieldSettingsViolation.PricedFieldHiddenFromPlayer);
            }
        }
        if (field.ValidForNpc && field.BoundTo != FieldBoundTo.Character)
        {
            violations.Add(FieldSettingsViolation.ClaimFieldValidForNpc);
        }
        if (field.Price != 0 && !field.SupportsPricingOnField)
        {
            violations.Add(FieldSettingsViolation.PriceNotSupportedByFieldType);
        }
        if (field.Type == ProjectFieldType.Header && field.MandatoryStatus != MandatoryStatus.Optional)
        {
            violations.Add(FieldSettingsViolation.HeaderCannotBeMandatory);
        }
        if (field.EditAccess == ProjectFieldEditAccess.ReadOnly)
        {
            if (field.MandatoryStatus != MandatoryStatus.Optional)
            {
                violations.Add(FieldSettingsViolation.ReadOnlyFieldCannotBeMandatory);
            }
            if (field.IsName)
            {
                violations.Add(FieldSettingsViolation.NameFieldCannotBeReadOnly);
            }
        }
        return violations;
    }

    /// <summary>
    /// Проверяет поле, которое выбирают полем-именем: само оно об этом ещё не знает
    /// (<see cref="ProjectFieldInfo.IsName"/>), поэтому <see cref="GetViolations"/> нарушения не увидит.
    /// </summary>
    public static void EnsureCanBeNameField(this ProjectFieldInfo field)
    {
        if (field.EditAccess == ProjectFieldEditAccess.ReadOnly)
        {
            throw new JoinRpgFieldSettingsViolationException(field, [FieldSettingsViolation.NameFieldCannotBeReadOnly]);
        }
    }

    /// <summary>
    /// Бросает <see cref="JoinRpgFieldSettingsViolationException"/>, если настройки поля нарушают правила.
    /// </summary>
    public static void EnsureSettingsValid(this ProjectFieldInfo field)
    {
        var violations = GetViolations(field);
        if (violations.Count > 0)
        {
            throw new JoinRpgFieldSettingsViolationException(field, violations);
        }
    }

    /// <summary>
    /// Ближайшие допустимые настройки — для переноса старых данных (копирование проекта), которые
    /// могли сохраниться до появления правил.
    /// </summary>
    /// <param name="field">Поле, настройки которого исправляем.</param>
    /// <param name="hasPrice">
    /// Будет ли поле влиять на взнос. По умолчанию — <see cref="ProjectFieldInfo.HasPrice"/>. Задают, когда
    /// перенесутся не все значения (копия проекта получает только активные): менять ради этого
    /// <see cref="ProjectFieldInfo.Variants"/> через <c>with</c> нельзя — упорядоченные значения
    /// (<see cref="ProjectFieldInfo.SortedVariants"/>) посчитаны в инициализаторе и остались бы старыми.
    /// </param>
    /// <remarks>
    /// Что игрок и так видит (поле, которое он может менять, поле, влияющее на взнос), делаем видимым
    /// игроку: скрытое от него поле становится <see cref="ProjectFieldVisibility.PlayerAndMaster"/>. Что ему не было видно, не раскрываем: скрытое поле убираем из распечаток.
    /// Недопустимое для типа или привязки (NPC у поля заявки, цена на поле со значениями,
    /// обязательность заголовка и поля «только для чтения») сбрасываем, а поле-имя «только для чтения» отдаём мастеру.
    /// Меняются только настройки, от которых не зависят
    /// вычисляемые в инициализаторах свойства <see cref="ProjectFieldInfo"/>, — поэтому <c>with</c> здесь безопасен.
    /// </remarks>
    public static ProjectFieldInfo MakeValid(ProjectFieldInfo field, bool? hasPrice = null)
    {
        // Цена на самом поле в HasPrice учитывается, только если тип её поддерживает, — поэтому
        // сброс цены ниже на взнос не влияет и HasPrice можно взять до него.
        var affectsFee = hasPrice ?? field.HasPrice;
        var visibility = !field.CanPlayerView && (field.EditAccess.CanPlayerEdit() || affectsFee)
            ? ProjectFieldVisibility.PlayerAndMaster
            : field.ProjectFieldVisibility;
        var editAccess = field.IsName && field.EditAccess == ProjectFieldEditAccess.ReadOnly
            ? ProjectFieldEditAccess.MasterOnly
            : field.EditAccess;
        return field with
        {
            EditAccess = editAccess,
            Price = field.SupportsPricingOnField ? field.Price : 0,
            ValidForNpc = field.ValidForNpc && field.BoundTo == FieldBoundTo.Character,
            MandatoryStatus = field.Type == ProjectFieldType.Header || editAccess == ProjectFieldEditAccess.ReadOnly
                ? MandatoryStatus.Optional
                : field.MandatoryStatus,
            ProjectFieldVisibility = visibility,
            IncludeInPrint = field.IncludeInPrint && visibility != ProjectFieldVisibility.MasterOnly,
        };
    }
}
