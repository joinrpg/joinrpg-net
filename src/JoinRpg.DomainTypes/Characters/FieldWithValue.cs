using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Characters;

/// <summary>
/// Значение поля. Неизменяемо: новое значение — новый объект, см. <see cref="WithValue"/>.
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

    private bool IsCheckboxOn => Value?.StartsWith(CheckboxValueOn) == true;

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
    /// Строгая проверка — при сохранении, в <see cref="NormalizeValueBeforeAssign"/>.
    /// </remarks>
    public IReadOnlyList<UserIdentification> UserIds
        => Field.Type.IsUserLink() ? ParseUserIds(Value, strict: false) : [];

    public bool HasEditableValue => !string.IsNullOrWhiteSpace(Value);

    public bool HasViewableValue => !string.IsNullOrWhiteSpace(Value) || !Field.CanHaveValue;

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
    /// Нормализует значение перед присваиванием полю. Для полей с вариантами проверяет корректность идентификаторов вариантов.
    /// Одни пробелы, как и список без единого варианта, — это пустое значение (<c>null</c>): в JSON такие значения
    /// не попадают, и обязательное поле стиралось бы в обход проверки.
    /// </summary>
    /// <param name="toAssign">Присваиваемое значение.</param>
    /// <param name="accessArguments">Права того, кто присваивает: варианты, закрытые для игроков, ставит только мастер.</param>
    /// <param name="allowInactiveVariants">
    /// Разрешить неактивные варианты, даже если их нет в текущем значении (восстановление, DRP, #5529) —
    /// см. <see cref="ProjectFieldInfo.ValidateVariantList"/>.
    /// </param>
    public string? NormalizeValueBeforeAssign(string? toAssign, AccessArguments accessArguments, bool allowInactiveVariants = false)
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
    /// Значит ли присланное значение то же, что уже записано (ADR037 §2): пустые значения равны между собой,
    /// варианты и пользователи сравниваются как множества, вид переводов строк не важен.
    /// </summary>
    /// <remarks>
    /// Допустимость значения не проверяется: уже выбранный вариант с тех пор могли выключить, и это всё то же значение.
    /// </remarks>
    /// <exception cref="FieldUserValueInvalidException">Прислан не список идентификаторов пользователей.</exception>
    public bool HasSameValue(string? other)
    {
        if (Value == other || (string.IsNullOrWhiteSpace(Value) && string.IsNullOrWhiteSpace(other)))
        {
            return true;
        }

        var otherField = WithValue(other);
        if (Field.Type == ProjectFieldType.Checkbox)
        {
            return IsCheckboxOn == otherField.IsCheckboxOn;
        }

        if (Field.HasValueList)
        {
            return SelectedIds.ToHashSet().SetEquals(otherField.SelectedIds);
        }

        if (Field.Type.IsUserLink())
        {
            return UserIds.ToHashSet().SetEquals(ParseUserIds(other, strict: true));
        }

        // Браузер присылает \r\n, а через API текст мог быть записан с \n
        return Value?.ReplaceLineEndings("\n") == other?.ReplaceLineEndings("\n");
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
            ProjectFieldType.Checkbox => HasEditableValue ? Field.Price : 0,
            ProjectFieldType.Number => TryConvertToInt() * Field.Price,
            ProjectFieldType.Dropdown => GetDropdownValues().Sum(v => v.Price),
            ProjectFieldType.MultiSelect => GetDropdownValues().Sum(v => v.Price),

            _ => throw new NotSupportedException("Can't calculate pricing"),
        };
    }

    private int TryConvertToInt() => int.TryParse(Value, out var result) ? result : 0;

}
