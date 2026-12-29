using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.Claims.UnifiedGrid;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Projects;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IUriLocator<UserIdentification>,
    IUriLocator<UserLinkViewModel>,
    IUriLocator<CharacterLinkSlimViewModel>,
    IUriLocator<ProjectIdentification>,
    IUriLocator<ClaimIdentification>,
    IUriLocator<CharacterIdentification>,
    IUriLocator<CharacterGroupIdentification>,
    IUriLocator<ProjectRolesListIdentification>,
    IUriLocator<ProjectFieldIdentification>,
    IUriLocator<ProjectFieldVariantIdentification>,
    IUriLocator<ProjectMasterIdentification>,
    IUriLocator<MyClaimInProjectIdentification>,
    ICharacterUriLocator,
    ICharacterGroupUriLocator,
    IProjectFieldUriLocator,
    IProjectUriLocator
{
    // Ссылки на персонажа, заявку и группу разбирает выгрузка DRP (MasterExportLinks) — форму не менять:
    // выгрузка пишет их через IUriService, который делегирует этому классу (ADR032).
    private Uri CharacterDetails(CharacterIdentification target)
        => Link($"/{target.ProjectId.Value}/character/{target.CharacterId}/details");

    Uri IUriLocator<UserIdentification>.GetUri(UserIdentification target) => UserDetails(target);

    Uri IUriLocator<UserLinkViewModel>.GetUri(UserLinkViewModel target)
    {
        if (target.ViewMode == ViewMode.Hide || target.UserId is not { } userId)
        {
            throw new InvalidOperationException("Should not have url of hidden");
        }
        return UserDetails(userId);
    }

    private Uri UserDetails(UserIdentification userId) => Link($"/user/{userId.Value}");

    Uri IUriLocator<CharacterLinkSlimViewModel>.GetUri(CharacterLinkSlimViewModel target) => CharacterDetails(target.CharacterId);

    Uri IUriLocator<ProjectIdentification>.GetUri(ProjectIdentification target) => Link($"/{target.Value}/home");

    Uri IUriLocator<ClaimIdentification>.GetUri(ClaimIdentification target)
        => Link($"/{target.ProjectId.Value}/claim/{target.ClaimId}");

    Uri IUriLocator<CharacterIdentification>.GetUri(CharacterIdentification target) => CharacterDetails(target);

    Uri IUriLocator<CharacterGroupIdentification>.GetUri(CharacterGroupIdentification target)
        => Link($"/{target.ProjectId.Value}/roles/{target.CharacterGroupId}/details");

    Uri IUriLocator<ProjectRolesListIdentification>.GetUri(ProjectRolesListIdentification target)
        => Link($"/{target.ProjectId.Value}/roleslist/{target.ProjectRolesListId}");

    Uri IUriLocator<ProjectFieldIdentification>.GetUri(ProjectFieldIdentification target) => FieldEditUri(target);

    Uri IUriLocator<ProjectFieldVariantIdentification>.GetUri(ProjectFieldVariantIdentification target) => FieldVariantEditUri(target);

    Uri IUriLocator<ProjectMasterIdentification>.GetUri(ProjectMasterIdentification target)
        => Link($"/{target.ProjectId.Value}/masters/edit?userId={target.UserId}");

    Uri IUriLocator<MyClaimInProjectIdentification>.GetUri(MyClaimInProjectIdentification target) => MyClaimUri(target.ProjectId);

    Uri ICharacterUriLocator.GetDetailsUri(CharacterIdentification characterId) => CharacterDetails(characterId);

    Uri ICharacterUriLocator.GetAddClaimUri(CharacterIdentification characterId)
        => Link($"/{characterId.ProjectId.Value}/character/{characterId.CharacterId}/apply");

    Uri ICharacterUriLocator.GetEditUri(CharacterIdentification characterId)
        => Link($"/{characterId.ProjectId.Value}/character/{characterId.CharacterId}/edit");

    Uri ICharacterGroupUriLocator.GetClaimListUri(CharacterGroupIdentification id)
        => ClaimGrid(id.ProjectId, new UgFilterView(UgStatusFilterView.Active, Group: id));

    Uri ICharacterGroupUriLocator.GetDiscussingClaimListUri(CharacterGroupIdentification id)
        => ClaimGrid(id.ProjectId, new UgFilterView(UgStatusFilterView.Discussion, Group: id));

    Uri ICharacterGroupUriLocator.GetCharacterListUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/characters/bygroup/{id.CharacterGroupId}");

    Uri ICharacterGroupUriLocator.GetReportUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/report");

    Uri ICharacterGroupUriLocator.GetSubscribeUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/subscribe/editforgroup/{id.CharacterGroupId}");

    Uri ICharacterGroupUriLocator.GetEditUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/edit");

    Uri ICharacterGroupUriLocator.GetDeleteUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/delete");

    // Параметр action'а так и называется — charactergroupid, в нижнем регистре.
    Uri ICharacterGroupUriLocator.GetCreateCharacterUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/character/create?charactergroupid={id.CharacterGroupId}");

    Uri ICharacterGroupUriLocator.GetAddGroupUri(CharacterGroupIdentification id)
        => Link($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/addgroup");

    Uri IProjectFieldUriLocator.GetListUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/fields/");

    Uri IProjectFieldUriLocator.GetEditUri(ProjectFieldIdentification fieldId) => FieldEditUri(fieldId);

    private Uri FieldEditUri(ProjectFieldIdentification fieldId)
        => Link($"/{fieldId.ProjectId.Value}/fields/edit?projectFieldId={fieldId.ProjectFieldId}");

    Uri IProjectFieldUriLocator.GetCreateVariantUri(ProjectFieldIdentification fieldId)
        => Link($"/{fieldId.ProjectId.Value}/fields/createvalue?projectFieldId={fieldId.ProjectFieldId}");

    Uri IProjectFieldUriLocator.GetEditVariantUri(ProjectFieldVariantIdentification variantId) => FieldVariantEditUri(variantId);

    private Uri FieldVariantEditUri(ProjectFieldVariantIdentification variantId)
        => Link($"/{variantId.FieldId.ProjectId.Value}/fields/editvalue?projectFieldId={variantId.FieldId.ProjectFieldId}&valueId={variantId.ProjectFieldVariantId}");

    Uri IProjectFieldUriLocator.GetFieldSettingsUri(ProjectIdentification projectId)
        => Link($"/{projectId.Value}/project/settings#settings-fields");

    Uri IProjectFieldUriLocator.GetContactSettingsUri(ProjectIdentification projectId)
        => Link($"/{projectId.Value}/project/settings#settings-contacts");

    Uri IProjectUriLocator.GetMyClaimUri(ProjectIdentification projectId) => MyClaimUri(projectId);

    private Uri MyClaimUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/myclaim");

    Uri IProjectUriLocator.GetAddClaimUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/apply");

    Uri IProjectUriLocator.GetCreatePlotUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/plots/create");

    Uri IProjectUriLocator.GetRolesListUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/roles");

    Uri IProjectUriLocator.GetCaptainCabinetUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/captain");

    Uri IProjectUriLocator.GetUnblockUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/unblock");

    Uri IProjectUriLocator.GetCreateCharacterUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/character/create");

    Uri IProjectUriLocator.GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds)
        => Link($"/{projectId.Value}/massmail/forclaims?claimIds={Escape(new CompressedIntList(claimIds))}");

    Uri IProjectUriLocator.GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => Link($"/{projectId.Value}/print/characterlist?characterIds={Escape(new CompressedIntList(characterIds))}");

    Uri IProjectUriLocator.GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => Link($"/{projectId.Value}/print/badges?characterIds={Escape(new CompressedIntList(characterIds))}");

    Uri IProjectUriLocator.GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => Link($"/{projectId.Value}/print/handoutonly?characterIds={Escape(new CompressedIntList(characterIds))}");

    Uri IProjectUriLocator.GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds)
        => Link($"/{projectId.Value}/print/stickers?characterIds={Escape(new CompressedIntList(characterIds))}");

    Uri IProjectUriLocator.GetRoleGridEditUri(ProjectRolesListIdentification rolesListId)
        => Link($"/{rolesListId.ProjectId.Value}/tools/roleslist/edit/{rolesListId.ProjectRolesListId}");

    Uri IProjectUriLocator.GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId)
        => Link($"/{rolesListId.ProjectId.Value}/roleslist/{rolesListId.ProjectRolesListId}/print");

    Uri IProjectUriLocator.GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly)
        => Link($"/{projectId.Value}/roles/print" + (groupId, hotOnly) switch
        {
            ({ } group, true) => $"?characterGroupId={group.CharacterGroupId}&hotOnly=true",
            ({ } group, false) => $"?characterGroupId={group.CharacterGroupId}",
            (null, true) => "?hotOnly=true",
            _ => "",
        });
}
