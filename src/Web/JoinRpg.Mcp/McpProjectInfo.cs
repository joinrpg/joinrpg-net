using System.Text.Json.Serialization;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>Проект в ответе <c>list_projects</c>.</summary>
public sealed class McpProjectHeader
{
    public required ProjectIdentification ProjectId { get; init; }

    public required string ProjectName { get; init; }
}

/// <summary>
/// Проект в ответе <c>get_project_overview</c>: только то, по чему модель выбирает поле. Полей
/// и вариантов бывают сотни, поэтому подробности отдаёт <c>get_project_fields</c>, а группы — <c>get_project_groups</c> (#6867).
/// </summary>
public sealed class McpProjectOverview
{
    public required ProjectIdentification ProjectId { get; init; }

    public required string ProjectName { get; init; }

    /// <summary>Только активные поля.</summary>
    public required McpProjectOverviewField[] Fields { get; init; }

    internal static McpProjectOverview From(ProjectIdentification projectId, ProjectOverview overview)
    {
        ProjectFieldInfo[] fields = [.. overview.Fields];
        var groupNames = GetGroupNames(fields, overview.Groups);
        return new McpProjectOverview
        {
            ProjectId = projectId,
            ProjectName = overview.ProjectName,
            Fields = [.. fields.Where(field => field.IsActive).Select(field => McpProjectOverviewField.From(projectId, field, groupNames))],
        };
    }

    /// <summary>
    /// Названия групп для <see cref="McpProjectOverviewField.ShowForGroups"/>. Спецгруппа названа по полю и
    /// варианту: иначе по названию «Да» не понять, что заполнить, чтобы персонаж в неё попал.
    /// </summary>
    private static Dictionary<int, string> GetGroupNames(ProjectFieldInfo[] fields, IEnumerable<ProjectOverviewGroup> groups)
    {
        var names = groups.ToDictionary(group => group.CharacterGroupId, group => group.CharacterGroupName);
        foreach (var field in fields)
        {
            if (field.SpecialGroupId is { } fieldGroupId)
            {
                names[fieldGroupId] = $"{field.FieldName}: любой вариант";
            }

            foreach (var variant in field.ValueList ?? [])
            {
                if (variant.CharacterGroupId is { } groupId)
                {
                    // Удалённый вариант новому персонажу не выбрать, хотя у старых он мог остаться.
                    var deleted = field.IsActive && variant.IsActive ? "" : " (удалён)";
                    names[groupId] = $"{field.FieldName}: {variant.Label}{deleted}";
                }
            }
        }
        return names;
    }
}

/// <summary>Поле в ответе <c>get_project_overview</c>. Смысл свойств — в <see cref="ProjectFieldInfo"/>.</summary>
public sealed class McpProjectOverviewField
{
    public required ProjectFieldIdentification ProjectFieldId { get; init; }

    public required string FieldName { get; init; }

    public required string FieldType { get; init; }

    public required FieldBoundToApi BoundTo { get; init; }

    public required FieldMandatoryStatusApi MandatoryStatus { get; init; }

    public required bool ValidForNpc { get; init; }

    /// <summary>Есть в ответе только у поля с именем: такое поле в проекте одно.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public required bool IsNameField { get; init; }

    /// <summary>
    /// Названия групп, для которых доступно поле; не заполнено — для всех. Без этого модель сочла бы обязательным
    /// поле, которого у персонажа не будет.
    /// </summary>
    public required string[]? ShowForGroups { get; init; }

    /// <summary>
    /// Названия активных вариантов, без id: по ним находят нужное поле, а id занимают в несколько раз больше места.
    /// Не заполнено у полей без вариантов.
    /// </summary>
    public required string[]? Variants { get; init; }

    internal static McpProjectOverviewField From(
        ProjectIdentification projectId, ProjectFieldInfo field, IReadOnlyDictionary<int, string> groupNames) => new()
        {
            ProjectFieldId = new ProjectFieldIdentification(projectId, field.ProjectFieldId),
            FieldName = field.FieldName,
            FieldType = field.FieldType,
            BoundTo = field.BoundTo,
            MandatoryStatus = field.MandatoryStatus,
            ValidForNpc = field.ValidForNpc,
            IsNameField = field.IsNameField,
            // Удалённой обычной группы среди названий нет: тогда её id, чтобы ограничение не потерялось.
            ShowForGroups = field.ShowForGroupIds.Count == 0
            ? null
            : [.. field.ShowForGroupIds.Select(id =>
                groupNames.GetValueOrDefault(id) ?? new CharacterGroupIdentification(projectId, id).ToString())],
            // Почему по типу, а не по пустоте списка, — см. McpProjectField.
            Variants = field.GetKind() == McpFieldKind.Variants
            ? [.. (field.ValueList ?? []).Where(variant => variant.IsActive).Select(variant => variant.Label)]
            : null,
        };
}

/// <summary>
/// Поле в ответе <c>get_project_fields</c>. Смысл свойств — в <see cref="ProjectFieldInfo"/>, здесь отличаются
/// только id (ADR036 §6).
/// </summary>
public sealed class McpProjectField
{
    public required ProjectFieldIdentification ProjectFieldId { get; init; }

    public required string FieldName { get; init; }

    public required bool IsActive { get; init; }

    public required string FieldType { get; init; }

    /// <summary>Не заполнено у полей без вариантов.</summary>
    public required McpProjectFieldVariant[]? ValueList { get; init; }

    public required string? ProgrammaticValue { get; init; }

    public required CharacterGroupIdentification? SpecialGroupId { get; init; }

    public required bool IsNameField { get; init; }

    public required bool IsDescriptionField { get; init; }

    public required FieldBoundToApi BoundTo { get; init; }

    public required FieldMandatoryStatusApi MandatoryStatus { get; init; }

    public required FieldVisibilityApi Visibility { get; init; }

    public required FieldEditAccessApi EditAccess { get; init; }

    public required bool CanPlayerEdit { get; init; }

    public required bool ShowOnUnApprovedClaims { get; init; }

    public required bool ValidForNpc { get; init; }

    public required CharacterGroupIdentification[] ShowForGroupIds { get; init; }

    internal static McpProjectField From(ProjectIdentification projectId, ProjectFieldInfo field)
    {
        var fieldId = new ProjectFieldIdentification(projectId, field.ProjectFieldId);
        return new McpProjectField
        {
            ProjectFieldId = fieldId,
            FieldName = field.FieldName,
            IsActive = field.IsActive,
            FieldType = field.FieldType,
            // У поля без вариантов контракт отдаёт пустой список. Есть ли варианты, решает тип: список может быть
            // пуст и у поля, в которое их ещё не добавили.
            ValueList = field.GetKind() == McpFieldKind.Variants
                ? [.. (field.ValueList ?? []).Select(variant => McpProjectFieldVariant.From(fieldId, variant))]
                : null,
            ProgrammaticValue = field.ProgrammaticValue,
            SpecialGroupId = CharacterGroupIdentification.FromOptional(projectId, field.SpecialGroupId),
            IsNameField = field.IsNameField,
            IsDescriptionField = field.IsDescriptionField,
            BoundTo = field.BoundTo,
            MandatoryStatus = field.MandatoryStatus,
            Visibility = field.Visibility,
            EditAccess = field.EditAccess,
            CanPlayerEdit = field.CanPlayerEdit,
            ShowOnUnApprovedClaims = field.ShowOnUnApprovedClaims,
            ValidForNpc = field.ValidForNpc,
            ShowForGroupIds = [.. field.ShowForGroupIds.Select(id => new CharacterGroupIdentification(projectId, id))],
        };
    }
}

/// <inheritdoc cref="ProjectFieldVariant"/>
public sealed class McpProjectFieldVariant
{
    public required ProjectFieldVariantIdentification ProjectFieldVariantId { get; init; }

    public required string Label { get; init; }

    public required bool IsActive { get; init; }

    public required string? Description { get; init; }

    public required string? MasterDescription { get; init; }

    public required string? ProgrammaticValue { get; init; }

    public required CharacterGroupIdentification? CharacterGroupId { get; init; }

    internal static McpProjectFieldVariant From(ProjectFieldIdentification fieldId, ProjectFieldVariant variant) => new()
    {
        ProjectFieldVariantId = new ProjectFieldVariantIdentification(fieldId, variant.ProjectFieldVariantId),
        Label = variant.Label,
        IsActive = variant.IsActive,
        Description = variant.Description,
        MasterDescription = variant.MasterDescription,
        ProgrammaticValue = variant.ProgrammaticValue,
        CharacterGroupId = CharacterGroupIdentification.FromOptional(fieldId.ProjectId, variant.CharacterGroupId),
    };
}

/// <summary>Обычная группа персонажей в ответе <c>get_project_groups</c>.</summary>
public sealed class McpProjectGroup
{
    public required CharacterGroupIdentification CharacterGroupId { get; init; }

    public required string CharacterGroupName { get; init; }

    public required CharacterGroupIdentification[] DirectParentGroupIds { get; init; }

    internal static McpProjectGroup From(ProjectIdentification projectId, ProjectOverviewGroup group) => new()
    {
        CharacterGroupId = new CharacterGroupIdentification(projectId, group.CharacterGroupId),
        CharacterGroupName = group.CharacterGroupName,
        DirectParentGroupIds = [.. group.DirectParentGroupIds.Select(id => new CharacterGroupIdentification(projectId, id))],
    };
}

/// <summary>Мастер в ответе <c>get_masters</c>.</summary>
public sealed class McpProjectMaster
{
    public required UserIdentification UserId { get; init; }

    public required string DisplayName { get; init; }

    public required string Role { get; init; }

    public required string? Description { get; init; }

    public required MasterPermissionApi[] Permissions { get; init; }

    internal static McpProjectMaster From(ProjectMaster master) => new()
    {
        UserId = new UserIdentification(master.UserId),
        DisplayName = master.DisplayName,
        Role = master.Role,
        Description = master.Description,
        Permissions = master.Permissions,
    };
}
