using System.Collections.ObjectModel;
using System.Text.Json;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.Helpers;

namespace JoinRpg.Domain;

public static class CustomFieldsExtensions
{
    public static string SerializeFields(this IEnumerable<FieldWithValue> fieldWithValues)
    {
        if (fieldWithValues == null)
        {
            throw new ArgumentNullException(nameof(fieldWithValues));
        }

        return
          JsonSerializer.Serialize(
            fieldWithValues
              .Where(v => v.HasEditableValue)
              .ToDictionary(pair => pair.Field.Id.ProjectFieldId, pair => pair.Value));
    }

    private static FieldLayerContainer DeserializeFieldValues(this IFieldContainter containter, ProjectInfo projectInfo)
    {
        return FieldLayerContainer.DeserializeFieldLayer(projectInfo, containter.JsonData);
    }

    /// <summary>
    /// Убирает из заявки значения полей «только для чтения», которые у персонажа уже заполнены: при принятии заявки
    /// её значения переезжают в персонажа, а такое поле не должен менять никто (ADR037 §2).
    /// </summary>
    /// <remarks>
    /// Игрок мог заполнить поле до того, как его закрыли. Если у персонажа оно пустое, введённое игроком остаётся.
    /// </remarks>
    public static void DropReadOnlyFieldsFilledInCharacter(this Claim claim, ProjectInfo projectInfo)
    {
        var characterLayer = claim.Character.DeserializeFieldValues(projectInfo);
        var claimLayer = claim.DeserializeFieldValues(projectInfo);

        var kept = claimLayer.FilterByPredicate(value =>
            value.Field is not { EditAccess: ProjectFieldEditAccess.ReadOnly, BoundTo: FieldBoundTo.Character }
            || characterLayer.LayerData.GetValueOrDefault(value.Field.Id)?.HasEditableValue != true);

        if (kept != claimLayer)
        {
            claim.JsonData = kept.LayerData.Values.SerializeFields();
        }
    }

    private static ReadOnlyCollection<FieldWithValue> GetFieldsForContainers(ProjectInfo project, params FieldLayerContainer?[] containers)
    {
        // Побеждает последний слой, где поле есть
        return project.SortedFields
            .Select(field => containers.WhereNotNull()
                .Select(container => container.LayerData.GetValueOrDefault(field.Id))
                .LastOrDefault(layerField => layerField is not null)
                ?? new FieldWithValue(field, value: null))
            .ToList()
            .AsReadOnly();
    }

    /// <remarks>
    /// Порядок слоёв важен: побеждает последний, то есть слой утверждённой заявки. Так же считает
    /// агрегат (<c>CharacterFieldLayers.GetAllFieldsForEdit</c>), а значит и путь записи — раньше
    /// показ и запись расходились бы, если бы одно и то же character-bound поле было записано
    /// в обоих слоях.
    /// </remarks>
    public static IReadOnlyCollection<FieldWithValue> GetFields(this Character character, ProjectInfo projectInfo)
        => GetFieldsForContainers(projectInfo,
            character.DeserializeFieldValues(projectInfo),
            character.ApprovedClaim is { } claim ? claim.DeserializeFieldValues(projectInfo) : null);

    public static IReadOnlyCollection<FieldWithValue> GetFields(this Claim claim, ProjectInfo projectInfo)
    {
        if (claim.IsApproved)
        {
            return claim.Character!.GetFields(projectInfo);
        }
        return GetFieldsForContainers(projectInfo,
                claim.Character.DeserializeFieldValues(projectInfo).PublicOnly(),
            claim.DeserializeFieldValues(projectInfo));
    }

    public static FieldWithValue? GetSingleField(this Claim claim, ProjectInfo projectInfo, ProjectFieldIdentification id)
    {
        return claim.GetFields(projectInfo).SingleOrDefault(f => f.Field.Id == id);
    }

}
