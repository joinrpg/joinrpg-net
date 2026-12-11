using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.Web.ProjectMasterTools.Badges;
using JoinRpg.Web.ProjectMasterTools.Finance;

namespace JoinRpg.Web.UriLocators;

public sealed partial class UriLocator :
    IBadgeTemplateUriLocator,
    IFinanceSettingsUriLocator
{
    Uri IBadgeTemplateUriLocator.GetListUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/tools/badges");

    Uri IBadgeTemplateUriLocator.GetCreateUri(ProjectIdentification projectId) => Link($"/{projectId.Value}/tools/badges/edit");

    Uri IBadgeTemplateUriLocator.GetEditUri(ProjectBadgeTemplateIdentification id)
        => Link($"/{id.ProjectId.Value}/tools/badges/edit/{id.ProjectBadgeTemplateId}");

    Uri IFinanceSettingsUriLocator.GetMasterSummaryExportUri(ProjectIdentification projectId, string token)
        => Link($"/{projectId.Value}/money/summarybymaster?token={Escape(token)}");
}
