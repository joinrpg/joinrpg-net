using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.ProjectMasterTools.Badges;
using JoinRpg.Web.ProjectMasterTools.Finance;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    // Токен выгрузки — hex (FinanceSettingsViewService), экранировать в нём нечего.
    private const string MasterSummaryToken = "0123456789abcdef0123456789abcdef";

    private static readonly LocatorCase[] BadgeTemplateCases =
    [
        Case<IBadgeTemplateUriLocator>(l => l.GetListUri(ProjectId),
            ExpectedEndpoint.PageAt("/GamePages/BadgeTemplates"),
            new { projectId = 1620 }),
        Case<IBadgeTemplateUriLocator>(l => l.GetCreateUri(ProjectId),
            ExpectedEndpoint.PageAt("/GamePages/BadgeTemplateEdit"),
            new { projectId = 1620, badgeTemplateId = (int?)null }),
        Case<IBadgeTemplateUriLocator>(l => l.GetEditUri(new ProjectBadgeTemplateIdentification(ProjectId, 7)),
            ExpectedEndpoint.PageAt("/GamePages/BadgeTemplateEdit"),
            new { projectId = 1620, badgeTemplateId = 7 }),
        Case<IUriLocator<ProjectBadgeTemplateIdentification>>(l => l.GetUri(new ProjectBadgeTemplateIdentification(ProjectId, 7)),
            ExpectedEndpoint.PageAt("/GamePages/BadgeTemplateEdit"),
            new { projectId = 1620, badgeTemplateId = 7 }),
    ];

    private static readonly LocatorCase[] FinanceSettingsCases =
    [
        Case<IFinanceSettingsUriLocator>(l => l.GetMasterSummaryExportUri(ProjectId, MasterSummaryToken),
            ExpectedEndpoint.ActionOf<FinancesController>(nameof(FinancesController.SummaryByMaster)),
            new { projectId = 1620, token = MasterSummaryToken }),
    ];
}
