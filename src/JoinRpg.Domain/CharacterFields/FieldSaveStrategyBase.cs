using System.Diagnostics.CodeAnalysis;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.CharacterFields;

internal abstract class FieldSaveStrategyBase(Claim? claim,
    Character? character,
    UserIdentification currentUserId,
    IFieldDefaultValueGenerator generator,
    ProjectInfo projectInfo,
    CharacterFieldLayers characterFieldLayers)
{
    protected Claim? Claim { get; } = claim;
    protected Character? Character { get; } = character;

    protected ProjectInfo ProjectInfo { get; } = projectInfo;

    protected CharacterFieldLayers CharacterFieldLayers { get; } = characterFieldLayers;

    protected AccessArguments AccessArguments { get; } = characterFieldLayers.AccessArguments;

    /// <summary>
    /// Режим сохранения. Задаётся инициализатором, а не параметром конструктора: от него зависят
    /// только обязательность, доступность и значения по умолчанию — это решает сама база, наследникам он не нужен.
    /// </summary>
    public FieldSaveMode Mode { get; init; } = FieldSaveMode.Normal;

    /// <summary>
    /// Персонаж, по которому внутри сохранения считаются обязательность полей и значения по умолчанию.
    /// <c>null</c> — «персонажа нет»: тогда доступны только поля без ограничения по группам.
    /// </summary>
    /// <param name="assigned">
    /// Слой со значениями всех полей после присваивания: от них зависят спецгруппы персонажа.
    /// </param>
    /// <remarks>
    /// Именно метод стратегии, а не EF-сущность: список групп персонажа по итогам операции
    /// известен только здесь, а присваивать сущностям внутри сохранения нельзя (см.
    /// <see cref="BuildResult"/>).
    /// </remarks>
    protected abstract IFieldAvailabilityTarget? GetAvailabilityTarget(FieldLayerContainer assigned);

    /// <summary>
    /// Персонаж, по которому решается, можно ли заполнить поле. Обычно тот же, что и в
    /// <see cref="GetAvailabilityTarget"/>.
    /// </summary>
    /// <inheritdoc cref="GetAvailabilityTarget" path="/param"/>
    protected virtual IFieldAvailabilityTarget? GetEditTarget(FieldLayerContainer assigned) => GetAvailabilityTarget(assigned);

    private Dictionary<ProjectFieldIdentification, FieldWithPreviousAndNewValue> UpdatedFields { get; } = [];

    /// <summary>
    /// Считает, что надо записать. Присваивать сущностям здесь ничего нельзя — это делает
    /// <see cref="FieldSaveHelper"/> по возвращённому результату.
    /// </summary>
    /// <param name="working">
    /// Слой со значениями всех полей проекта после присваивания и генерации значений по
    /// умолчанию — то, что будет сохранено.
    /// </param>
    protected abstract (CharacterUpdate? Character, FieldLayerContainer? ClaimFields) BuildResult(
        FieldLayerContainer working);

    /// <summary>Собирает слой из готовых значений полей.</summary>
    protected FieldLayerContainer Layer(IEnumerable<FieldWithValue> values)
        => new(ProjectInfo, values.ToDictionary(v => v.Field.Id));

    private void EnsureEditAccess(FieldWithValue field)
    {
        // Перенос и восстановление данных обходят только запрет «никто не меняет»: права — как у поля «только мастер».
        var editAccess = IsReadOnly(field) && Mode != FieldSaveMode.Normal
            ? AccessArguments.MasterAccess
            : field.Field.HasEditAccess(AccessArguments);
        if (!editAccess)
        {
            throw new NoAccessToProjectException(ProjectInfo, currentUserId);
        }
    }

    private static bool IsReadOnly(FieldWithValue field) => field.Field.EditAccess == ProjectFieldEditAccess.ReadOnly;

    /// <summary>
    /// Returns true is the value has changed
    /// </summary>
    private bool AssignFieldValue(Dictionary<int, FieldWithValue> fields, FieldWithValue field, string? newValue)
    {
        if (field.Value == newValue)
        {
            return false;
        }

        var updated = new FieldWithPreviousAndNewValue(field, newValue);

        UpdatedFields[field.Field.Id] = updated;

        fields[field.Field.Id.ProjectFieldId] = updated.New;

        return true;
    }

    private string? GenerateDefaultValue(FieldWithValue field)
    {
        return field.Field.BoundTo switch
        {
            FieldBoundTo.Character => generator.CreateDefaultValue(Character, field),
            FieldBoundTo.Claim => generator.CreateDefaultValue(Claim, field),
            _ => throw new ArgumentOutOfRangeException(),
        };
    }

    private void GenerateDefaultValues(Dictionary<int, FieldWithValue> fields, IFieldAvailabilityTarget? target)
    {
        // Снимок: присваивание заменяет элементы словаря, перебирать его самого при этом нельзя
        foreach (var field in fields.Values.Where(
            f => !f.HasEditableValue && f.Field.CanHaveValue &&
                 f.Field.IsAvailableForTarget(target)).ToList())
        {
            var newValue = GenerateDefaultValue(field);

            var normalizedValue = field.NormalizeValueBeforeAssign(newValue, AccessArguments);

            _ = AssignFieldValue(fields, field, normalizedValue);
        }
    }

    private void AssignValues(FieldLayerContainer fieldsToSet, Dictionary<int, FieldWithValue> fields)
    {
        foreach (var (fieldId, valueToSet) in fieldsToSet.LayerData)
        {
            var field = fields[fieldId.ProjectFieldId];

            if (!field.Field.CanHaveValue)
            {
                throw new FieldCannotHaveValueException(field.Field.Name);
            }

            // Только мастеру: игрок получает обычный отказ в доступе ниже, что бы он ни прислал. Иначе по разнице
            // ответов можно было бы подобрать скрытое от него значение (ADR037 §2).
            if (IsReadOnly(field) && Mode == FieldSaveMode.Normal && AccessArguments.MasterAccess)
            {
                if (!field.HasSameValue(valueToSet.Value))
                {
                    throw new FieldReadOnlyException(field.Field.Id, field.Field.Name);
                }

                // Внешняя программа может слать все поля сразу: то же значение — не изменение и не ошибка.
                continue;
            }

            EnsureEditAccess(field);

            // Восстановление возвращает выбранный когда-то вариант, даже если его с тех пор выключили.
            var normalizedValue = field.NormalizeValueBeforeAssign(
                valueToSet.Value,
                AccessArguments,
                allowInactiveVariants: Mode == FieldSaveMode.Restore);

            _ = AssignFieldValue(fields, field, normalizedValue);
        }
    }

    /// <summary>
    /// Проверяет присвоенное: обязательное поле не очищено, недоступное — не заполнено. Идёт после присваивания
    /// всех полей: выбранный вариант меняет спецгруппы персонажа, а с ними — доступность других полей.
    /// </summary>
    private void EnsureAssignedValuesAllowed(
        FieldLayerContainer fieldsToSet,
        Dictionary<int, FieldWithValue> fields,
        IFieldAvailabilityTarget? target,
        IFieldAvailabilityTarget? editTarget)
    {
        foreach (var fieldId in fieldsToSet.LayerData.Keys)
        {
            var field = fields[fieldId.ProjectFieldId];

            if (field.Value is null && FieldIsMandatory(field, target))
            {
                ThrowRequiredField(field);
            }

            // Уже заполненное недоступное поле можно менять и очищать, как в форме на сайте.
            if (Mode != FieldSaveMode.AllowUnavailable
                && UpdatedFields.TryGetValue(fieldId, out var updated)
                && !updated.Previous.HasEditableValue
                && updated.New.HasEditableValue)
            {
                // Раньше проверки заявки: удалённое поле не станет доступно, даже если заявку принять.
                if (!field.Field.IsAvailableForTarget(editTarget))
                {
                    // Игроку название не сообщаем: само существование такого поля может быть секретом.
                    throw new FieldNotAvailableException(field.Field.Id, AccessArguments.MasterAccess ? field.Field.Name : null);
                }

                if (!FieldWillBeSaved(field))
                {
                    throw new ClaimFieldWithoutApprovedClaimException(field.Field.Id, field.Field.Name);
                }
            }
        }
    }

    protected virtual bool FieldIsMandatory(FieldWithValue field, IFieldAvailabilityTarget? target)
        => field.Field.MandatoryStatus == MandatoryStatus.Required && field.Field.IsAvailableForTarget(target);

    /// <summary><c>false</c> — писать значение некуда: это поле заявки, а принятой заявки у персонажа нет.</summary>
    protected virtual bool FieldWillBeSaved(FieldWithValue field) => true;

    [DoesNotReturn]
    protected abstract void ThrowRequiredField(FieldWithValue field);

    /// <param name="fieldsToSet">
    /// Поля, которые надо изменить. Это дельта, а не полный слой: поля, которых в нём нет,
    /// сохраняют текущее значение. Пустой слой — не менять ничего (тогда сохранение сводится
    /// к генерации значений по умолчанию и пересчёту спецгрупп).
    /// </param>
    public FieldSaveResult PerformSave(FieldLayerContainer fieldsToSet)
    {
        var fields = CharacterFieldLayers.GetAllFieldsForEdit().ToDictionary(f => f.Field.Id.ProjectFieldId);

        AssignValues(fieldsToSet, fields);

        // Восстановление пишет значения как были: пустое обязательное или заполненное недоступное поле там не
        // ошибка, а значений по умолчанию у восстановленных данных не было — не придумываем их.
        if (Mode != FieldSaveMode.Restore)
        {
            var assigned = Layer(fields.Values);
            var target = GetAvailabilityTarget(assigned);
            EnsureAssignedValuesAllowed(fieldsToSet, fields, target, GetEditTarget(assigned));
            GenerateDefaultValues(fields, target);
        }

        var (character, claimFields) = BuildResult(Layer(fields.Values));
        return new FieldSaveResult(UpdatedFields.Values, character, claimFields);
    }
}
