using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Characters;

/// <summary>
/// Значение поля. Неизменяемо: новое значение — новый объект. Присланное значение ставит <see cref="AssignValue"/>,
/// он его проверяет; <see cref="WithValue"/> берёт значение как есть.
/// </summary>
public sealed class FieldWithValue
{
    private IReadOnlyList<int> SelectedIds { get; }

    public FieldWithValue(ProjectFieldInfo field, string? value)
    {
        Field = field;
        Value = value;
        SelectedIds = field.HasValueList ? value?.ParseToIntList() ?? [] : [];
    }

    public ProjectFieldInfo Field { get; }

    public string? Value { get; }

    public FieldWithValue WithValue(string? value) => new(Field, value);

    /// <summary>
    /// Поле с присланным, но не сохранённым значением — чтобы снова показать форму после ошибки. Варианты, которые
    /// при сохранении были бы отклонены, отбрасываются: выбранный вариант форма показывает всегда, и запрос с id
    /// закрытого варианта раскрыл бы игроку его название.
    /// </summary>
    public FieldWithValue WithPostedValue(string value, AccessArguments accessArguments)
        => WithValue(Field.HasValueList
            ? string.Join(',', value.ParseToIntList().Intersect(Field.GetAllowedVariantIds(SelectedIds, accessArguments)))
            : value);

    public string DisplayString
    {
        get
        {
            if (Field.Type == ProjectFieldType.Checkbox)
            {
                return IsCheckboxOn ? "☑️" : "☐";
            }

            if (Field.HasValueList)
            {
                return
                    Field.Variants.Where(dv =>
                            SelectedIds.Contains(dv.Id.ProjectFieldVariantId))
                        .Select(dv => dv.Label)
                        .JoinStrings(", ");
            }

            return Value ?? "";
        }
    }

    /// <summary>
    /// Текст значения для выгрузки в таблицу. Отличается от <see cref="DisplayString"/> только у чекбоксов:
    /// «☑️» и «☐» в Excel почти неотличимы, поэтому там «да» и «нет».
    /// </summary>
    public string ExportString
        => Field.Type == ProjectFieldType.Checkbox
            ? (IsCheckboxOn ? CheckboxExportOn : CheckboxExportOff)
            : DisplayString;

    /// <summary>
    /// Отмечен ли чекбокс. У полей других типов всегда <c>false</c>.
    /// </summary>
    /// <remarks>
    /// Непустое значение ещё не значит «отмечен»: снятый чекбокс форма присылает как «false»
    /// (см. <see cref="WithPostedValue"/>).
    /// </remarks>
    public bool IsCheckboxOn => Field.Type == ProjectFieldType.Checkbox && Value?.StartsWith(CheckboxValueOn) == true;

    // TODO[Localize]
    public const string CheckboxExportOn = "да";
    // TODO[Localize]
    public const string CheckboxExportOff = "нет";

    /// <summary>
    /// Идентификаторы пользователей для полей-ссылок на пользователя (ADR017).
    /// Отдельно от <see cref="SelectedIds"/>: те заполняются только у полей со списком вариантов.
    /// </summary>
    /// <remarks>
    /// Читает терпимо: мусор в уже сохранённом значении не должен ронять показ страницы.
    /// Строгая проверка — при сохранении, в <see cref="AssignValue"/>.
    /// </remarks>
    public IReadOnlyList<UserIdentification> UserIds
        => Field.Type.IsUserLink() ? ParseUserIds(Value, strict: false) : [];

    public bool HasEditableValue => !string.IsNullOrWhiteSpace(Value);

    public bool HasViewableValue => !string.IsNullOrWhiteSpace(Value) || !Field.CanHaveValue;

    /// <summary>Показывать ли поле: есть что показать, хватает прав и поле не скрыто от персонажа.</summary>
    /// <inheritdoc cref="IsAvailableOrFilled" path="/remarks"/>
    public bool CanView(AccessArguments accessArguments, IFieldAvailabilityTarget? target)
        => HasViewableValue && Field.HasViewAccess(accessArguments) && IsAvailableOrFilled(target);

    /// <summary>Давать ли править поле: правка разрешена, хватает прав и поле не скрыто от персонажа.</summary>
    /// <inheritdoc cref="IsAvailableOrFilled" path="/remarks"/>
    public bool CanEdit(AccessArguments accessArguments, IFieldAvailabilityTarget? target)
        => accessArguments.EditAllowed && Field.HasEditAccess(accessArguments) && IsAvailableOrFilled(target);

    /// <summary>
    /// Доступно ли поле персонажу или уже заполнено: значение недоступного поля не прячем, его можно менять и очищать.
    /// </summary>
    /// <remarks>
    /// Спрашивать надо у поля с сохранённым значением, а не с присланным (<see cref="WithPostedValue"/>): иначе запрос
    /// с id скрытого поля показал бы его.
    /// </remarks>
    private bool IsAvailableOrFilled(IFieldAvailabilityTarget? target)
        => HasEditableValue || Field.IsAvailableForTarget(target);

    public IEnumerable<ProjectFieldVariant> GetPossibleValues(AccessArguments modelAccessArguments)
        => Field.GetPossibleVariants(modelAccessArguments, SelectedIds);

    public IEnumerable<(ProjectFieldVariant variant, bool selected)> GetPossibleVariantsWithSelection(AccessArguments modelAccessArguments)
        => Field.GetPossibleVariants(modelAccessArguments, SelectedIds)
        .Select(variant => (variant, SelectedIds.Contains(variant.Id.ProjectFieldVariantId)));

    public IEnumerable<ProjectFieldVariant> GetDropdownValues() => Field.SortedVariants.Where(v => SelectedIds.Contains(v.Id.ProjectFieldVariantId));

    public IEnumerable<CharacterGroupIdentification> GetSpecialGroupsToApply() => Field.HasSpecialGroup ? GetDropdownValues().Select(c => c.CharacterGroupId).WhereNotNull() : [];

    public override string ToString() => $"{Field.Name}={Value}";

    public const string CheckboxValueOn = "on";

    /// <summary>
    /// Поле с новым значением: проверенным и приведённым к виду, в котором оно хранится. Для полей с вариантами
    /// проверяет корректность идентификаторов вариантов.
    /// </summary>
    /// <remarks>
    /// Право менять само поле (<see cref="ProjectFieldInfo.HasEditAccess"/>) здесь не проверяется: значение по умолчанию
    /// при сохранении игроком пишется и в поля, которые правит только мастер.
    /// </remarks>
    /// <param name="value">Присваиваемое значение.</param>
    /// <param name="accessArguments">Права того, кто присваивает: варианты, закрытые для игроков, ставит только мастер.</param>
    /// <param name="allowInactiveVariants">
    /// Разрешить неактивные варианты, даже если их нет в текущем значении (восстановление, DRP, #5529) —
    /// см. <see cref="ProjectFieldInfo.ValidateVariantList"/>.
    /// </param>
    /// <exception cref="FieldCannotHaveValueException">У поля не бывает значения.</exception>
    public FieldWithValue AssignValue(string? value, AccessArguments accessArguments, bool allowInactiveVariants = false)
    {
        if (!Field.CanHaveValue)
        {
            throw new FieldCannotHaveValueException(Field.Name);
        }

        return WithValue(NormalizeValueBeforeAssign(value, accessArguments, allowInactiveVariants));
    }

    /// <remarks>
    /// Одни пробелы, как и список без единого варианта, — это пустое значение (<c>null</c>): в JSON такие значения
    /// не попадают, и обязательное поле стиралось бы в обход проверки.
    /// </remarks>
    private string? NormalizeValueBeforeAssign(string? toAssign, AccessArguments accessArguments, bool allowInactiveVariants)
    {
        var normalized = Field.Type switch
        {
            ProjectFieldType.Checkbox => toAssign?.StartsWith(CheckboxValueOn) == true
                                ? CheckboxValueOn
                                : "",
            _ => string.IsNullOrWhiteSpace(toAssign) ? null : toAssign,
        };

        if (normalized is not null && Field.HasValueList)
        {
            var newIds = normalized.ParseToIntList();
            Field.ValidateVariantList(newIds, SelectedIds, accessArguments, allowInactiveVariants);
            normalized = newIds.Count == 0 ? null : normalized;
        }

        if (normalized is not null && Field.Type.IsUserLink())
        {
            var userIds = ParseUserIds(normalized, strict: true);
            // У мультивыбора идентификаторов может быть сколько угодно, у одиночного — не больше одного
            if (!Field.Type.IsMultiUserLink() && userIds.Count > 1)
            {
                throw new FieldUserValueInvalidException(Field.Id, normalized);
            }
            normalized = userIds.Count == 0 ? null : userIds.Select(id => id.Value.ToString()).JoinStrings(",");
        }

        return normalized;
    }

    /// <summary>
    /// Разбирает значение поля-ссылки на пользователя. Дубликаты отбрасываются, порядок сохраняется.
    /// </summary>
    /// <param name="value">Сырое значение поля — идентификаторы через запятую</param>
    /// <param name="strict">
    /// true — нераспознанный кусок значения бросает <see cref="FieldUserValueInvalidException"/>,
    /// false — молча пропускается.
    /// </param>
    private List<UserIdentification> ParseUserIds(string? value, bool strict)
    {
        var result = new List<UserIdentification>();
        if (string.IsNullOrWhiteSpace(value))
        {
            return result;
        }

        foreach (var part in value.Split(','))
        {
            var trimmed = part.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            // UserIdentification.TryParse не принимает неположительные значения
            if (!UserIdentification.TryParse(trimmed, null, out var userId))
            {
                if (strict)
                {
                    throw new FieldUserValueInvalidException(Field.Id, value);
                }
                continue;
            }

            if (!result.Contains(userId))
            {
                result.Add(userId);
            }
        }

        return result;
    }

    public int GetCurrentFee()
    {
        if (!Field.SupportsPricing)
        {
            return 0;
        }
        return Field.Type
        switch
        {
            ProjectFieldType.Checkbox => IsCheckboxOn ? Field.Price : 0,
            ProjectFieldType.Number => TryConvertToInt() * Field.Price,
            ProjectFieldType.Dropdown => GetDropdownValues().Sum(v => v.Price),
            ProjectFieldType.MultiSelect => GetDropdownValues().Sum(v => v.Price),

            _ => throw new NotSupportedException("Can't calculate pricing"),
        };
    }

    private int TryConvertToInt() => int.TryParse(Value, out var result) ? result : 0;

}
