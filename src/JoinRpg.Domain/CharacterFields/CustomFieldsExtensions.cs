using JoinRpg.DomainTypes.Characters;
using JoinRpg.Helpers;

namespace JoinRpg.Domain;

public static class CustomFieldsExtensions
{
    private static FieldLayerContainer DeserializeFieldValues(this IFieldContainter containter, ProjectInfo projectInfo)
    {
        return FieldLayerContainer.DeserializeFieldLayer(projectInfo, containter.JsonData);
    }

    /// <summary>Слой со всеми полями проекта: незаполненные — с пустым значением.</summary>
    private static FieldLayerContainer GetFieldsForContainers(ProjectInfo project, params FieldLayerContainer?[] containers)
    {
        // Побеждает последний слой, где поле есть
        return FieldLayerContainer.Empty(project).WithValues(project.SortedFields
            .Select(field => containers.WhereNotNull()
                .Select(container => container.GetFieldById(field.Id))
                .LastOrDefault(layerField => layerField is not null)
                ?? new FieldWithValue(field, value: null)));
    }

    /// <remarks>
    /// Порядок слоёв важен: побеждает последний, то есть слой утверждённой заявки. Так же считает
    /// агрегат (<c>CharacterFieldLayers.GetMergedLayer</c>), а значит и путь записи — раньше
    /// показ и запись расходились бы, если бы одно и то же character-bound поле было записано
    /// в обоих слоях.
    /// </remarks>
    public static FieldLayerContainer GetFields(this Character character, ProjectInfo projectInfo)
        => GetFieldsForContainers(projectInfo,
            character.DeserializeFieldValues(projectInfo),
            character.ApprovedClaim is { } claim ? claim.DeserializeFieldValues(projectInfo) : null);

    public static FieldLayerContainer GetFields(this Claim claim, ProjectInfo projectInfo)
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
        return claim.GetFields(projectInfo).GetFieldById(id);
    }

}
