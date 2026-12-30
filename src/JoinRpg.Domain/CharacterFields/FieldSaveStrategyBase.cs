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

    private void EnsureEditAccess(FieldWithValue field)
    {
        var editAccess = field.Field.HasEditAccess(AccessArguments);
        if (!editAccess)
        {
            throw new NoAccessToProjectException(ProjectInfo, currentUserId);
        }
    }

    private FieldDefaultValueContext CreateDefaultValueContext()
        => new(
            Character?.CharacterName,
            Claim is { IsApproved: true } ? new UserIdentification(Claim.PlayerUserId) : null);

    /// <summary>Слой, где пустые доступные поля заполнены значениями по умолчанию.</summary>
    private FieldLayerContainer GenerateDefaultValues(FieldLayerContainer assigned, IFieldAvailabilityTarget? target)
    {
        var context = CreateDefaultValueContext();

        return assigned.WithValues(assigned.LayerData.Values
            .Where(f => !f.HasEditableValue && f.Field.CanHaveValue && f.Field.IsAvailableForTarget(target))
            .Select(f => f.AssignValue(generator.CreateDefaultValue(f.Field, context), AccessArguments)));
    }

    /// <summary>Слой <paramref name="original"/> с присвоенными значениями из <paramref name="fieldsToSet"/>.</summary>
    private FieldLayerContainer AssignValues(FieldLayerContainer original, FieldLayerContainer fieldsToSet)
    {
        return original.WithValues(fieldsToSet.LayerData.Select(
            pair => AssignValue(original.LayerData[pair.Key], pair.Value.Value)));
    }

    private FieldWithValue AssignValue(FieldWithValue field, string? valueToSet)
    {
        // Раньше присваивания: в его ошибках есть название поля, а закрытое поле игроку раскрывать нельзя.
        EnsureEditAccess(field);

        // Восстановление возвращает выбранный когда-то вариант, даже если его с тех пор выключили.
        return field.AssignValue(valueToSet, AccessArguments, allowInactiveVariants: Mode == FieldSaveMode.Restore);
    }

    /// <summary>
    /// Поля, значение которых по итогам сохранения изменилось. Сравниваются начало и конец: поле, которое очистили
    /// и тут же заполнили значением по умолчанию, хранит исходное значение, а не пустое.
    /// </summary>
    private static IReadOnlyCollection<FieldWithPreviousAndNewValue> GetUpdatedFields(
        FieldLayerContainer original,
        FieldLayerContainer working)
        => [.. working.Except(original).LayerData.Values
            .Select(field => new FieldWithPreviousAndNewValue(original.LayerData[field.Field.Id], field.Value))];

    /// <summary>
    /// Проверяет присвоенное: обязательное поле не очищено, недоступное — не заполнено. Идёт после присваивания
    /// всех полей: выбранный вариант меняет спецгруппы персонажа, а с ними — доступность других полей.
    /// </summary>
    private void EnsureAssignedValuesAllowed(
        FieldLayerContainer fieldsToSet,
        FieldLayerContainer original,
        FieldLayerContainer assigned,
        IFieldAvailabilityTarget? target,
        IFieldAvailabilityTarget? editTarget)
    {
        foreach (var fieldId in fieldsToSet.LayerData.Keys)
        {
            var field = assigned.LayerData[fieldId];

            // Пустое обязательное поле заявки не мешает, пока нет принятой заявки: заполнить его негде.
            if (field.Value is null && FieldWillBeSaved(field) && field.Field.IsMandatoryForTarget(target))
            {
                ThrowRequiredField(field);
            }

            // Уже заполненное недоступное поле можно менять и очищать, как в форме на сайте.
            if (Mode != FieldSaveMode.AllowUnavailable
                && !original.LayerData[fieldId].HasEditableValue
                && field.HasEditableValue)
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
        var original = CharacterFieldLayers.GetMergedLayer();

        var working = AssignValues(original, fieldsToSet);

        // Восстановление пишет значения как были: пустое обязательное или заполненное недоступное поле там не
        // ошибка, а значений по умолчанию у восстановленных данных не было — не придумываем их.
        if (Mode != FieldSaveMode.Restore)
        {
            var target = GetAvailabilityTarget(working);
            EnsureAssignedValuesAllowed(fieldsToSet, original, working, target, GetEditTarget(working));
            working = GenerateDefaultValues(working, target);
        }

        var (character, claimFields) = BuildResult(working);
        return new FieldSaveResult(GetUpdatedFields(original, working), character, claimFields);
    }
}
