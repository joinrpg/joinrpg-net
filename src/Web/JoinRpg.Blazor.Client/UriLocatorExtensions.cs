using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.Web.Accommodation;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.Plots;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Projects;
using JoinRpg.Web.ProjectMasterTools.Badges;
using JoinRpg.Web.ProjectMasterTools.Finance;
using JoinRpg.Web.Schedule;

namespace JoinRpg.Blazor.Client;

public static class UriLocatorExtensions
{
    private class UriLocator :
        IUriLocator<UserLinkViewModel>, IUriLocator<CharacterLinkSlimViewModel>,
        IUriLocator<ProjectIdentification>, IUriLocator<ClaimIdentification>, IUriLocator<CharacterIdentification>,
        IUriLocator<CharacterGroupIdentification>, IUriLocator<PlotFolderIdentification>,
        IUriLocator<ProjectRolesListIdentification>,
        ICharacterUriLocator, ICharacterGroupUriLocator, IProjectFieldUriLocator,
        IScheduleUriLocator, IProjectUriLocator, IPlotUriLocator, IAccommodationUriLocator, IBadgeTemplateUriLocator,
        IFinanceSettingsUriLocator, IExpensesUriLocator
    {
        Uri IUriLocator<ProjectRolesListIdentification>.GetUri(ProjectRolesListIdentification target)
            => new($"/{target.ProjectId.Value}/roleslist/{target.ProjectRolesListId}", UriKind.Relative);

        Uri IFinanceSettingsUriLocator.GetMasterSummaryExportUri(ProjectIdentification projectId, string token) =>
            new($"/{projectId.Value}/money/SummaryByMaster?token={token}", UriKind.Relative);

        Uri IExpensesUriLocator.GetExpensesUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/money/expenses", UriKind.Relative);

        Uri IBadgeTemplateUriLocator.GetListUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/tools/badges", UriKind.Relative);

        Uri IBadgeTemplateUriLocator.GetCreateUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/tools/badges/edit", UriKind.Relative);

        Uri IBadgeTemplateUriLocator.GetEditUri(ProjectBadgeTemplateIdentification id) =>
            new($"/{id.ProjectId.Value}/tools/badges/edit/{id.ProjectBadgeTemplateId}", UriKind.Relative);

        public Uri GetUri(ClaimIdentification target) => new Uri($"/{target.ProjectId.Value}/claim/{target.ClaimId}/edit", UriKind.Relative);

        public Uri GetUri(CharacterIdentification target) => new Uri($"/{target.ProjectId.Value}/character/{target.CharacterId}/details", UriKind.Relative);

        Uri ICharacterUriLocator.GetDetailsUri(CharacterIdentification characterId) => GetUri(characterId);
        Uri ICharacterUriLocator.GetAddClaimUri(CharacterIdentification characterId) => new Uri($"/{characterId.ProjectId.Value}/character/{characterId.CharacterId}/apply", UriKind.Relative);
        Uri ICharacterUriLocator.GetEditUri(CharacterIdentification characterId) => new Uri($"/{characterId.ProjectId.Value}/character/{characterId.CharacterId}/edit", UriKind.Relative);

        Uri IUriLocator<UserLinkViewModel>.GetUri(UserLinkViewModel target)
        {
            if (target.ViewMode == ViewMode.Hide || target.UserId is not { } userId)
            {
                throw new InvalidOperationException("Should not have url of hidden");
            }
            return new($"/user/{userId.Value}", UriKind.Relative);
        }

        Uri IUriLocator<CharacterLinkSlimViewModel>.GetUri(CharacterLinkSlimViewModel target) => GetUri(target.CharacterId);

        Uri IUriLocator<CharacterGroupIdentification>.GetUri(CharacterGroupIdentification target)
            => new($"/{target.ProjectId.Value}/roles/{target.CharacterGroupId}/details", UriKind.Relative);

        Uri IUriLocator<PlotFolderIdentification>.GetUri(PlotFolderIdentification target)
            => new($"/{target.ProjectId.Value}/plots/edit?PlotFolderId={target.PlotFolderId}", UriKind.Relative);

        Uri IUriLocator<ProjectIdentification>.GetUri(ProjectIdentification target) => new($"/{target.Value}/home", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetClaimListUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/claims", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetDiscussingClaimListUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/claims/DiscussingForGroup?characterGroupId={id.CharacterGroupId}", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetCharacterListUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/characters/bygroup/{id.CharacterGroupId}", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetReportUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/report", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetSubscribeUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/subscribe/editforgroup/{id.CharacterGroupId}", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetEditUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/edit", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetDeleteUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/delete", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetCreateCharacterUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/character/create?charactergroupid={id.CharacterGroupId}", UriKind.Relative);

        Uri ICharacterGroupUriLocator.GetAddGroupUri(CharacterGroupIdentification id) =>
            new($"/{id.ProjectId.Value}/roles/{id.CharacterGroupId}/addgroup", UriKind.Relative);

        Uri IProjectFieldUriLocator.GetEditUri(ProjectFieldIdentification fieldId) =>
            new($"/{fieldId.ProjectId.Value}/fields/Edit?projectFieldId={fieldId.ProjectFieldId}", UriKind.Relative);

        Uri IProjectFieldUriLocator.GetCreateVariantUri(ProjectFieldIdentification fieldId) =>
            new($"/{fieldId.ProjectId.Value}/fields/CreateValue?projectFieldId={fieldId.ProjectFieldId}", UriKind.Relative);

        Uri IProjectFieldUriLocator.GetEditVariantUri(ProjectFieldVariantIdentification variantId) =>
            new($"/{variantId.FieldId.ProjectId.Value}/fields/EditValue?projectFieldId={variantId.FieldId.ProjectFieldId}&valueId={variantId.ProjectFieldVariantId}", UriKind.Relative);

        Uri IProjectFieldUriLocator.GetFieldSettingsUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/project/settings#settings-fields", UriKind.Relative);

        Uri IProjectFieldUriLocator.GetContactSettingsUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/project/settings#settings-contacts", UriKind.Relative);

        Uri IScheduleUriLocator.GetScheduleUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/schedule", UriKind.Relative);

        Uri IScheduleUriLocator.GetIcalUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/schedule/ical", UriKind.Relative);

        Uri IScheduleUriLocator.GetFullScreenUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/schedule/full", UriKind.Relative);

        Uri IAccommodationUriLocator.GetRoomTypesListUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/rooms", UriKind.Relative);

        Uri IAccommodationUriLocator.GetAddRoomTypeUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/rooms/AddRoomType", UriKind.Relative);

        Uri IAccommodationUriLocator.GetEditRoomTypeUri(AccommodationTypeIdentification roomTypeId) =>
            new($"/{roomTypeId.ProjectId.Value}/rooms/{roomTypeId.AccommodationTypeId}/edit", UriKind.Relative);

        Uri IAccommodationUriLocator.GetRoomTypeDetailsUri(AccommodationTypeIdentification roomTypeId) =>
            new($"/{roomTypeId.ProjectId.Value}/rooms/{roomTypeId.AccommodationTypeId}/details", UriKind.Relative);

        Uri IAccommodationUriLocator.GetAccommodationReportExcelUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/rooms/report?Export=xlsx", UriKind.Relative);

        Uri IAccommodationUriLocator.GetRoomTypeClaimListUri(AccommodationTypeIdentification roomTypeId) =>
            new($"/{roomTypeId.ProjectId.Value}/claims/by-roomtype/{roomTypeId.AccommodationTypeId}", UriKind.Relative);

        Uri IAccommodationUriLocator.GetClaimsWithoutRoomTypeListUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/claims/without-roomtype", UriKind.Relative);

        Uri IProjectUriLocator.GetMyClaimUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/myclaim", UriKind.Relative);

        Uri IProjectUriLocator.GetAddClaimUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/apply", UriKind.Relative);

        Uri IProjectUriLocator.GetCreatePlotUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/plots/create", UriKind.Relative);

        Uri IProjectUriLocator.GetRolesListUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/roles", UriKind.Relative);

        Uri IProjectUriLocator.GetCaptainCabinetUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/captain", UriKind.Relative);

        Uri IProjectUriLocator.GetCreateCharacterUri(ProjectIdentification projectId) =>
            new($"/{projectId.Value}/character/create", UriKind.Relative);

        Uri IProjectUriLocator.GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds) =>
            // В CompressedIntList только [A-Za-z0-9_,] — в query экранировать нечего (сервер тоже не экранирует).
            new($"/{projectId.Value}/massmail/ForClaims?ClaimIds={new CompressedIntList(claimIds)}", UriKind.Relative);

        Uri IProjectUriLocator.GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
            new($"/{projectId.Value}/print/CharacterList?CharacterIds={new CompressedIntList(characterIds)}", UriKind.Relative);

        Uri IProjectUriLocator.GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
            new($"/{projectId.Value}/print/Badges?CharacterIds={new CompressedIntList(characterIds)}", UriKind.Relative);

        Uri IProjectUriLocator.GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
            new($"/{projectId.Value}/print/HandoutOnly?CharacterIds={new CompressedIntList(characterIds)}", UriKind.Relative);

        Uri IProjectUriLocator.GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
            new($"/{projectId.Value}/print/Stickers?CharacterIds={new CompressedIntList(characterIds)}", UriKind.Relative);

        Uri IProjectUriLocator.GetRoleGridEditUri(ProjectRolesListIdentification rolesListId) =>
            new($"/{rolesListId.ProjectId.Value}/tools/roleslist/edit/{rolesListId.ProjectRolesListId}", UriKind.Relative);

        Uri IProjectUriLocator.GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId) =>
            new($"/{rolesListId.ProjectId.Value}/roleslist/{rolesListId.ProjectRolesListId}/print", UriKind.Relative);

        Uri IProjectUriLocator.GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly) =>
            new($"/{projectId.Value}/roles/print{(groupId, hotOnly) switch
            {
                ({ } group, true) => $"?characterGroupId={group.CharacterGroupId}&hotOnly=true",
                ({ } group, false) => $"?characterGroupId={group.CharacterGroupId}",
                (null, true) => "?hotOnly=true",
                _ => "",
            }}", UriKind.Relative);

        Uri IPlotUriLocator.GetElementInFolderUri(PlotElementIdentification elementId) =>
            new($"/{elementId.ProjectId.Value}/plots/edit?PlotFolderId={elementId.PlotFolderId.PlotFolderId}#{PlotElementAnchor.For(elementId)}", UriKind.Relative);

        // В PlotElementId(1620-17-230) только буквы, цифры, дефис и скобки — в query экранировать нечего (сервер тоже не экранирует).
        Uri IPlotUriLocator.GetEditElementUri(PlotElementIdentification elementId) =>
            new($"/{elementId.ProjectId.Value}/plots/EditElement?elementId={elementId}", UriKind.Relative);

        Uri IPlotUriLocator.GetCopyElementUri(PlotElementIdentification elementId) =>
            new($"/{elementId.ProjectId.Value}/plots/CreateElement?PlotFolderId={elementId.PlotFolderId.PlotFolderId}&copyFrom={elementId}", UriKind.Relative);

        Uri IPlotUriLocator.GetVersionUri(PlotVersionIdentification versionId) =>
            new($"/{versionId.ProjectId.Value}/plots/ShowElementVersion?PlotFolderId={versionId.PlotFolderId.PlotFolderId}&PlotElementId={versionId.PlotElementId.PlotElementId}&Version={versionId.Version}", UriKind.Relative);

        Uri IPlotUriLocator.GetPrintVersionUri(PlotVersionIdentification versionId) =>
            new($"/{versionId.ProjectId.Value}/plots/ShowElementVersion?PlotFolderId={versionId.PlotFolderId.PlotFolderId}&PlotElementId={versionId.PlotElementId.PlotElementId}&Version={versionId.Version}&PrintMode=True", UriKind.Relative);
    }
    public static IServiceCollection AddUriLocator(this IServiceCollection serviceCollection)
    {
        var locator = new UriLocator();
        return serviceCollection
            .AddSingleton<IUriLocator<UserLinkViewModel>>(locator)
            .AddSingleton<IUriLocator<ProjectIdentification>>(locator)
            .AddSingleton<IUriLocator<ClaimIdentification>>(locator)
            .AddSingleton<IUriLocator<CharacterLinkSlimViewModel>>(locator)
            .AddSingleton<IUriLocator<CharacterGroupIdentification>>(locator)
            .AddSingleton<IUriLocator<PlotFolderIdentification>>(locator)
            .AddSingleton<IUriLocator<ProjectRolesListIdentification>>(locator)
            .AddSingleton<ICharacterUriLocator>(locator)
            .AddSingleton<ICharacterGroupUriLocator>(locator)
            .AddSingleton<IProjectFieldUriLocator>(locator)
            .AddSingleton<IScheduleUriLocator>(locator)
            .AddSingleton<IProjectUriLocator>(locator)
            .AddSingleton<IPlotUriLocator>(locator)
            .AddSingleton<IAccommodationUriLocator>(locator)
            .AddSingleton<IBadgeTemplateUriLocator>(locator)
            .AddSingleton<IFinanceSettingsUriLocator>(locator)
            .AddSingleton<IExpensesUriLocator>(locator)
            ;
    }
}
