using JoinRpg.Data.Interfaces;
using JoinRpg.Domain;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Projects;

internal class ProjectApiViewService(
    IProjectMetadataRepository projectMetadataRepository,
    IProjectRepository projectRepository,
    IProjectMasterProfileRepository masterProfileRepository,
    ICurrentUserAccessor currentUserAccessor
        ) : IProjectApiViewService
{
    public async Task<ProjectFieldsMetadata> GetFieldsMetadata(ProjectIdentification projectId)
    {
        var project = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = project.RequestMasterAccess(currentUserAccessor);

        return new ProjectFieldsMetadata
        {
            ProjectId = project.ProjectId,
            ProjectName = project.ProjectName,
            Fields = MapFields(project),
        };
    }

    public async Task<ProjectOverview> GetOverview(ProjectIdentification projectId)
    {
        var project = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = project.RequestMasterAccess(currentUserAccessor);

        return new ProjectOverview
        {
            ProjectId = project.ProjectId,
            ProjectName = project.ProjectName,
            Fields = MapFields(project),
            Groups = project.GroupTree.AllGroups
                .Where(group => group.IsActive)
                .Select(group => new ProjectOverviewGroup
                {
                    CharacterGroupId = group.Id.CharacterGroupId,
                    CharacterGroupName = group.Name,
                    // При удалении группы ссылка на неё у подгрупп остаётся, а в этом списке самой группы нет.
                    DirectParentGroupIds = [.. group.DirectParentGroupIds
                        .Where(id => project.GroupTree.GetGroupByIdOrDefault(id) is { IsActive: true })
                        .Select(id => id.CharacterGroupId)],
                    IsSpecial = group.IsSpecial,
                }),
        };
    }

    public async Task<IReadOnlyCollection<ProjectMaster>> GetMasters(ProjectIdentification projectId)
    {
        var project = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = project.RequestMasterAccess(currentUserAccessor);

        var profiles = await masterProfileRepository.GetMasterProfiles(projectId);

        // Join сохраняет порядок Masters — тот же, что на странице мастеров.
        return [.. project.Masters.Join(
            profiles,
            master => master.UserId,
            profile => profile.UserId,
            (master, profile) => new ProjectMaster
            {
                UserId = master.UserId.Value,
                DisplayName = master.Name.DisplayName,
                Role = profile.Role.Value,
                Description = profile.Description?.Value,
                Permissions = ProjectMasterApiMapper.MapPermissions(master.Permissions),
                ExternalKeys = [.. profile.ExternalKeys.Select(key => key.Value)],
            })];
    }

    private static IEnumerable<JoinRpg.XGameApi.Contract.ProjectFieldInfo> MapFields(ProjectInfo project) =>
        project.SortedFields.Select(field =>
            new JoinRpg.XGameApi.Contract.ProjectFieldInfo
            {
                FieldName = field.Name,
                ProjectFieldId = field.Id.ProjectFieldId,
                IsActive = field.IsActive,
                FieldType = field.Type.ToString(),
                ProgrammaticValue = field.ProgrammaticValue,
                SpecialGroupId = field.SpecialGroupId?.CharacterGroupId,
                IsNameField = field.IsName,
                IsDescriptionField = field.IsDescription,
                BoundTo = ProjectFieldApiMapper.MapBoundTo(field.BoundTo),
                MandatoryStatus = ProjectFieldApiMapper.MapMandatoryStatus(field.MandatoryStatus),
                Visibility = ProjectFieldApiMapper.MapVisibility(field.ProjectFieldVisibility),
                EditAccess = ProjectFieldApiMapper.MapEditAccess(field.EditAccess),
                CanPlayerEdit = field.CanPlayerEdit,
                ShowOnUnApprovedClaims = field.ShowOnUnApprovedClaims,
                ValidForNpc = field.ValidForNpc,
                ShowForGroupIds = [.. field.GroupsAvailableForIds.Select(id => id.CharacterGroupId)],
                ValueList = field.SortedVariants.Select(variant =>
                    new JoinRpg.XGameApi.Contract.ProjectFieldVariant
                    {
                        ProjectFieldVariantId = variant.Id.ProjectFieldVariantId,
                        Label = variant.Label,
                        IsActive = variant.IsActive,
                        Description = variant.Description.ToHtmlString().Value,
                        MasterDescription =
                            variant.MasterDescription.ToHtmlString().Value,
                        ProgrammaticValue = variant.ProgrammaticValue,
                        CharacterGroupId = variant.CharacterGroupId?.CharacterGroupId,
                    }),
            });

    public async Task<IEnumerable<ProjectHeader>> GetActiveProjects(UserIdentification userId)
    {
        return (await projectRepository.GetPersonalizedProjectsBySpecification(ProjectListSpecification.MyActiveProjects(userId)))
            .Select(p => new ProjectHeader { ProjectId = p.ProjectId, ProjectName = p.ProjectName });
    }

    public async Task<IEnumerable<ProjectHeader>> ListMasterProjects(UserIdentification userId)
    {
        return (await projectRepository.GetPersonalizedProjectsBySpecification(ProjectListSpecification.ActiveWithMyMasterAccess(userId)))
            .Where(p => p.HasMyMasterAccess)
            .Select(p => new ProjectHeader { ProjectId = p.ProjectId, ProjectName = p.ProjectName });
    }
}
