using System.Text.Json;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Helpers;

namespace JoinRpg.DomainTypes.Characters;

/// <summary>
/// Контейнер, связывающий метаданные проекта с послойными данными полей персонажа.
/// Слой — это срез значений полей, загруженный из внешнего источника (например, JSON).
/// </summary>
public class FieldLayerContainer
{
    public ProjectInfo ProjectInfo { get; }

    /// <summary>
    /// Поля слоя по идентификатору — для перебора в расчётах. Порядок словарь не обещает: для показа — <see cref="SortedFields"/>.
    /// Одно поле — <see cref="GetFieldById"/> или индексатор слоя.
    /// </summary>
    public IReadOnlyDictionary<ProjectFieldIdentification, FieldWithValue> LayerData { get; }

    /// <summary>
    /// Поля слоя в порядке полей проекта. В отличие от <see cref="ProjectInfo.SortedFields"/> — со значениями
    /// и только те, которые есть в слое.
    /// </summary>
    public IReadOnlyCollection<FieldWithValue> SortedFields
        => field ??= [.. ProjectInfo.SortedFields.Select(f => GetFieldById(f.Id)).WhereNotNull()];

    /// <summary>
    /// Слой из «сырых» значений полей: из JSON, из формы или из API. Значение нулябельно —
    /// <c>null</c> означает «поле не заполнено».
    /// </summary>
    /// <exception cref="JoinRpgEntityNotFoundException">
    /// В наборе есть поле, которого нет в проекте.
    /// </exception>
    public FieldLayerContainer(ProjectInfo projectInfo, IReadOnlyDictionary<int, string?> layerData)
        : this(projectInfo, CreateLayerData(projectInfo, layerData))
    {
    }

    /// <summary>
    /// Слой из «сырых» значений полей с типизированными id. <c>null</c> значения — «поле не заполнено».
    /// </summary>
    /// <exception cref="ArgumentException">Поле из другого проекта.</exception>
    /// <exception cref="JoinRpgEntityNotFoundException">В наборе есть поле, которого нет в проекте.</exception>
    public FieldLayerContainer(ProjectInfo projectInfo, IReadOnlyDictionary<ProjectFieldIdentification, string?> layerData)
        : this(projectInfo, CreateLayerData(projectInfo, layerData))
    {
    }

    /// <summary>Поле слоя; <c>null</c> — такого поля в слое нет.</summary>
    public FieldWithValue? GetFieldById(ProjectFieldIdentification fieldId) => LayerData.GetValueOrDefault(fieldId);

    /// <summary>
    /// Поле слоя, которое в нём точно есть: например, любое поле проекта в полном слое
    /// (<see cref="CharacterFieldLayers.GetMergedLayer"/>).
    /// </summary>
    /// <exception cref="KeyNotFoundException">Такого поля в слое нет.</exception>
    public FieldWithValue this[ProjectFieldIdentification fieldId] => LayerData[fieldId];

    /// <summary>
    /// Значение поля в этом слое. <c>null</c>, если поля в слое нет или оно не заполнено.
    /// </summary>
    public string? GetValue(ProjectFieldInfo field) => GetFieldById(field.Id)?.Value;

    /// <summary>
    /// Имя персонажа из поля-имени. <c>null</c>, если такое поле в проекте не настроено или не заполнено.
    /// </summary>
    public string? GetCharacterName()
        => ProjectInfo.CharacterNameField is { } field && GetValue(field) is { } name && !string.IsNullOrWhiteSpace(name)
            ? name
            : null;

    /// <summary>
    /// Описание персонажа из поля-описания. <c>null</c>, только если такое поле в проекте не настроено; пустое
    /// описание — это <see cref="MarkdownString"/> с пустой строкой.
    /// </summary>
    public MarkdownString? GetCharacterDescription()
        => ProjectInfo.CharacterDescriptionField is { } field ? new MarkdownString(GetValue(field) ?? "") : null;

    /// <summary>Спецгруппы, которые дают выбранные в слое варианты.</summary>
    public IEnumerable<CharacterGroupIdentification> GetSpecialGroupsToApply()
        => LayerData.Values.SelectMany(field => field.GetSpecialGroupsToApply());

    /// <summary>Взнос по платным полям слоя.</summary>
    public FieldsFeeSubtotal GetFeeSubtotal()
    {
        FieldWithValue[] pricedFields = [.. LayerData.Values.Where(field => field.Field.HasPrice)];
        return new FieldsFeeSubtotal(pricedFields.Sum(field => field.GetCurrentFee()), pricedFields.Length);
    }

    /// <summary>Пустой слой — «полей нет» / «ничего не меняем».</summary>
    public static FieldLayerContainer Empty(ProjectInfo projectInfo)
        => new(projectInfo, new Dictionary<ProjectFieldIdentification, FieldWithValue>());

    public FieldLayerContainer(ProjectInfo projectInfo, IReadOnlyDictionary<ProjectFieldIdentification, FieldWithValue> layerData)
    {
        ProjectInfo = projectInfo;
        LayerData = layerData;
    }

    private static Dictionary<ProjectFieldIdentification, FieldWithValue> CreateLayerData(ProjectInfo projectInfo, IReadOnlyDictionary<int, string?> layerData)
    {
        var result = new Dictionary<ProjectFieldIdentification, FieldWithValue>(layerData.Count);

        foreach (var (fieldId, value) in layerData)
        {
            var field = projectInfo.GetFieldById(new ProjectFieldIdentification(projectInfo.ProjectId, fieldId));
            result.Add(field.Id, new FieldWithValue(field, value));
        }

        return result;
    }

    private static Dictionary<ProjectFieldIdentification, FieldWithValue> CreateLayerData(ProjectInfo projectInfo, IReadOnlyDictionary<ProjectFieldIdentification, string?> layerData)
    {
        var result = new Dictionary<ProjectFieldIdentification, FieldWithValue>(layerData.Count);

        foreach (var (fieldId, value) in layerData)
        {
            if (fieldId.ProjectId != projectInfo.ProjectId)
            {
                throw new ArgumentException($"Поле {fieldId} из другого проекта", nameof(layerData));
            }
            var field = projectInfo.GetFieldById(fieldId);
            result.Add(field.Id, new FieldWithValue(field, value));
        }

        return result;
    }

    /// <summary>
    /// Копия слоя без полей, которые такому зрителю не видны.
    /// </summary>
    /// <remarks>
    /// Обобщение <see cref="PublicOnly"/>: для игрока без доступа к персонажу даёт ровно тот же
    /// набор (непубличные character-bound поля отсекаются по <c>AnyAccessToCharacter</c>), но
    /// правило записано один раз — через <see cref="ProjectFieldInfo.HasViewAccess"/>.
    ///
    /// Фильтровать слой нужно осознанно и на месте: <see cref="CharacterInfo"/>.GetFieldLayers
    /// отдаёт слой персонажа как есть, потому что поверх него считаются в том числе взносы
    /// (см. <c>FinanceExtensions</c>), а там фильтрация по правам всё сломала бы.
    /// </remarks>
    public FieldLayerContainer VisibleFor(AccessArguments accessArguments)
        => FilterByPredicate(field => field.Field.HasViewAccess(accessArguments));

    /// <summary>
    ///   Возвращает копию контейнера только с публичными полями.
    /// </summary>
    public FieldLayerContainer PublicOnly() => FilterByPredicate(field => field.Field.IsPublic);

    /// <summary>
    /// Слой только с теми полями, для которых <paramref name="predicate"/> вернул <c>true</c>. Если подошли все —
    /// этот же объект, а не копия.
    /// </summary>
    public FieldLayerContainer FilterByPredicate(Func<FieldWithValue, bool> predicate)
    {
        var filtered = LayerData
            .Where(kvp => predicate(kvp.Value))
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        if (filtered.Count == LayerData.Count)
        {
            return this;
        }

        return new FieldLayerContainer(ProjectInfo, filtered);
    }

    /// <summary>
    /// Копия слоя, где значения полей из <paramref name="values"/> заменены или добавлены; остальные — как были.
    /// </summary>
    public FieldLayerContainer WithValues(IEnumerable<FieldWithValue> values)
    {
        var result = new Dictionary<ProjectFieldIdentification, FieldWithValue>(LayerData);

        foreach (var value in values)
        {
            result[value.Field.Id] = value;
        }

        return new FieldLayerContainer(ProjectInfo, result);
    }

    /// <summary>Слой только с полями персонажа или только с полями заявки.</summary>
    public FieldLayerContainer BoundTo(FieldBoundTo boundTo) => FilterByPredicate(field => field.Field.BoundTo == boundTo);

    /// <summary>Слой только с теми полями, значение которых отличается от значения в <paramref name="other"/>.</summary>
    /// <remarks>
    /// Сравниваются значения, а не наличие поля: <c>null</c> и отсутствующее поле — одно и то же, а пустая строка
    /// (снятый чекбокс) от них отличается. Поля, которые есть только в <paramref name="other"/>, в результат
    /// не попадают, поэтому все изменения видны, лишь если этот слой полный
    /// (<see cref="CharacterFieldLayers.GetMergedLayer"/>).
    /// </remarks>
    public FieldLayerContainer Except(FieldLayerContainer other)
        => FilterByPredicate(field => field.Value != other.GetValue(field.Field));

    /// <summary>JSON слоя для хранения в базе; незаполненные поля не пишутся.</summary>
    public string SerializeFieldLayer()
        => JsonSerializer.Serialize(
            LayerData.Values
                .Where(field => field.HasEditableValue)
                .ToDictionary(field => field.Field.Id.ProjectFieldId, field => field.Value));

    /// <summary>Слой из JSON, записанного <see cref="SerializeFieldLayer"/>.</summary>
    public static FieldLayerContainer DeserializeFieldLayer(ProjectInfo projectInfo, string? jsonData)
    {
        // System.Text.Json бросает на пустой/null строке, поэтому отдаём пустой словарь явно
        // (Newtonsoft.Json на "" возвращал null -> []).
        var dict = string.IsNullOrEmpty(jsonData)
            ? []
            : JsonSerializer.Deserialize<Dictionary<int, string?>>(jsonData) ?? [];
        try
        {
            return new FieldLayerContainer(projectInfo, dict);
        }
        catch (JoinRpgEntityNotFoundException ex)
        {
            // Id полей здесь из БД, а не из запроса: промах — порча данных. Пусть будет 500 с
            // записью в логе, а не тихий 404, прячущий целиком сетку или выгрузку (#6504).
            throw new InvalidOperationException(
                $"Сохранённые значения полей ссылаются на поле, которого нет в проекте {projectInfo.ProjectId}", ex);
        }
    }

    public FieldWithValue? GetFromLayer(ProjectFieldIdentification fieldId, AccessArguments accessArguments)
    {
        var field = ProjectInfo.GetFieldById(fieldId);
        if (!field.HasViewAccess(accessArguments))
        {
            return null;
        }

        return GetFieldById(fieldId) ?? (!field.CanHaveValue ? new FieldWithValue(field, null) : null);
    }

    /// <summary>
    /// Только изменяемые поля и их значения — без <see cref="ProjectInfo"/>.
    /// </summary>
    /// <remarks>
    /// Контейнер попадает в логи как аргумент операций props-сервисов, а он по устройству
    /// (ADR013, ADR014) несёт в себе весь <see cref="ProjectInfo"/>: поля проекта с вариантами,
    /// дерево групп, мастеров с почтой. Разворачивать это в лог незачем, поэтому шаблоны логируют
    /// аргумент без деструктуризации (<c>{arguments}</c>, не <c>{@arguments}</c>) — и вся выдача
    /// определяется этим методом.
    /// </remarks>
    public override string ToString()
        => $"FieldLayer({LayerData.Values.Select(f => f.ToString()).JoinStrings(", ")})";
}
