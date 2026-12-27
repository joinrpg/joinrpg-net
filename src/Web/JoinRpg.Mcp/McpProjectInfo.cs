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
/// Проект в ответе <c>get_project_overview</c>. Смысл полей — в <see cref="ProjectOverview"/> и вложенных в него
/// контрактах x-game-api, здесь отличаются только id (ADR036 §6).
/// </summary>
public sealed class McpProjectOverview
{
    public required ProjectIdentification ProjectId { get; init; }

    public required string ProjectName { get; init; }

    public required McpProjectField[] Fields { get; init; }

    public required McpProjectGroup[] Groups { get; init; }

    internal static McpProjectOverview From(ProjectIdentification projectId, ProjectOverview overview) => new()
    {
        ProjectId = projectId,
        ProjectName = overview.ProjectName,
        Fields = [.. overview.Fields.Select(field => McpProjectField.From(projectId, field))],
        Groups = [.. overview.Groups.Select(group => McpProjectGroup.From(projectId, group))],
    };
}

/// <inheritdoc cref="ProjectFieldInfo"/>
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

/// <inheritdoc cref="ProjectOverviewGroup"/>
public sealed class McpProjectGroup
{
    public required CharacterGroupIdentification CharacterGroupId { get; init; }

    public required string CharacterGroupName { get; init; }

    public required CharacterGroupIdentification[] DirectParentGroupIds { get; init; }

    public required bool IsSpecial { get; init; }

    internal static McpProjectGroup From(ProjectIdentification projectId, ProjectOverviewGroup group) => new()
    {
        CharacterGroupId = new CharacterGroupIdentification(projectId, group.CharacterGroupId),
        CharacterGroupName = group.CharacterGroupName,
        DirectParentGroupIds = [.. group.DirectParentGroupIds.Select(id => new CharacterGroupIdentification(projectId, id))],
        IsSpecial = group.IsSpecial,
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
