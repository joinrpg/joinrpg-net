using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Projects;
using static JoinRpg.Portal.Test.UriRouting.LocatorTestIds;

namespace JoinRpg.Portal.Test.UriRouting;

public partial class UriLocatorRouteTests
{
    private static readonly ClaimIdentification ClaimId = new(ProjectId, 4242);
    private static readonly ProjectRolesListIdentification RolesListId = new(ProjectId, 77);
    private static readonly ProjectFieldIdentification FieldId = new(ProjectId, 7);
    private static readonly ProjectFieldVariantIdentification VariantId = new(FieldId, 3);

    // Подряд идущие id сжимаются в диапазон, разрывы дают запятую — она должна пережить экранирование.
    private static readonly int[] DenseIds = [13, 14, 15];
    private static readonly int[] SparseIds = [100, 200, 300];

    private static readonly LocatorCase[] EntityLinkCases =
    [
        Case<IUriLocator<UserIdentification>>(l => l.GetUri(new UserIdentification(512)),
            ExpectedEndpoint.ActionOf<UserController>(nameof(UserController.Details)),
            new { userId = 512 }),
        Case<IUriLocator<UserLinkViewModel>>(l => l.GetUri(new UserLinkViewModel(new UserIdentification(512), "Игрок", ViewMode.Show, null)),
            ExpectedEndpoint.ActionOf<UserController>(nameof(UserController.Details)),
            new { userId = 512 }),
        Case<IUriLocator<CharacterLinkSlimViewModel>>(l => l.GetUri(new CharacterLinkSlimViewModel(CharId, "Персонаж", true, ViewMode.Show)),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Details)),
            new { projectId = 1620, characterId = 999 }),
        // Что так же работают остальные типы id, проверяет UriLocatorTest.
        Case<IUriLocator<IProjectEntityId>>(l => l.GetUri(CharId),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Details)),
            new { projectId = 1620, characterId = 999 }),
        Case<IUriLocator<ProjectIdentification>>(l => l.GetUri(ProjectId),
            ExpectedEndpoint.ActionOf<GameController>(nameof(GameController.Details)),
            new { projectId = 1620 }),
        Case<IUriLocator<ClaimIdentification>>(l => l.GetUri(ClaimId),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.Edit)),
            new { projectId = 1620, claimId = 4242 }),
        Case<IUriLocator<CharacterIdentification>>(l => l.GetUri(CharId),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Details)),
            new { projectId = 1620, characterId = 999 }),
        Case<IUriLocator<CharacterGroupIdentification>>(l => l.GetUri(GroupId),
            ExpectedEndpoint.ActionOf<GameGroupsController>(nameof(GameGroupsController.Details)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<IUriLocator<ProjectRolesListIdentification>>(l => l.GetUri(RolesListId),
            ExpectedEndpoint.PageAt("/GamePages/ProjectRoleListView"),
            new { projectId = 1620, id = 77 }),
        Case<IUriLocator<ProjectFieldIdentification>>(l => l.GetUri(FieldId),
            ExpectedEndpoint.PageAt("/GamePages/FieldEdit"),
            new { projectId = 1620, projectFieldId = 7 }),
        Case<IUriLocator<ProjectFieldVariantIdentification>>(l => l.GetUri(VariantId),
            ExpectedEndpoint.ActionOf<GameFieldController>(nameof(GameFieldController.EditValue)),
            new { projectId = 1620, projectFieldId = 7, valueId = 3 }),
        Case<IUriLocator<ProjectMasterIdentification>>(l => l.GetUri(new ProjectMasterIdentification(ProjectId, 512)),
            ExpectedEndpoint.ActionOf<AclController>(nameof(AclController.Edit)),
            new { projectId = 1620, userId = 512 }),
        Case<IUriLocator<MyClaimInProjectIdentification>>(l => l.GetUri(new MyClaimInProjectIdentification(ProjectId)),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.MyClaim)),
            new { projectId = 1620 }),
    ];

    private static readonly LocatorCase[] CharacterCases =
    [
        Case<ICharacterUriLocator>(l => l.GetDetailsUri(CharId),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Details)),
            new { projectId = 1620, characterId = 999 }),
        Case<ICharacterUriLocator>(l => l.GetAddClaimUri(CharId),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.AddForCharacter)),
            new { projectId = 1620, characterId = 999 }),
        // GET и POST Edit живут на одном пути — проверяем, что метод разводит их.
        Case<ICharacterUriLocator>(l => l.GetEditUri(CharId),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Edit)),
            new { projectId = 1620, characterId = 999 }),
    ];

    private static readonly LocatorCase[] CharacterGroupCases =
    [
        Case<ICharacterGroupUriLocator>(l => l.GetClaimListUri(GroupId),
            ExpectedEndpoint.ActionOf<ClaimListController>(nameof(ClaimListController.ListForGroup)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetDiscussingClaimListUri(GroupId),
            ExpectedEndpoint.ActionOf<ClaimListController>(nameof(ClaimListController.DiscussingForGroup)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetCharacterListUri(GroupId),
            ExpectedEndpoint.ActionOf<CharacterListController>(nameof(CharacterListController.ByGroup)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetReportUri(GroupId),
            ExpectedEndpoint.PageAt("/GamePages/GroupReportView"),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetSubscribeUri(GroupId),
            ExpectedEndpoint.ActionOf<GameSubscribeController>(nameof(GameSubscribeController.EditForGroup)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetEditUri(GroupId),
            ExpectedEndpoint.ActionOf<GameGroupsController>(nameof(GameGroupsController.Edit)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetDeleteUri(GroupId),
            ExpectedEndpoint.ActionOf<GameGroupsController>(nameof(GameGroupsController.Delete)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetCreateCharacterUri(GroupId),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Create)),
            new { projectId = 1620, characterGroupId = 43014 }),
        Case<ICharacterGroupUriLocator>(l => l.GetAddGroupUri(GroupId),
            ExpectedEndpoint.ActionOf<GameGroupsController>(nameof(GameGroupsController.AddGroup)),
            new { projectId = 1620, characterGroupId = 43014 }),
    ];

    private static readonly LocatorCase[] ProjectFieldCases =
    [
        Case<IProjectFieldUriLocator>(l => l.GetListUri(ProjectId),
            ExpectedEndpoint.ActionOf<GameFieldController>(nameof(GameFieldController.Index)),
            new { projectId = 1620 }),
        Case<IProjectFieldUriLocator>(l => l.GetEditUri(FieldId),
            ExpectedEndpoint.PageAt("/GamePages/FieldEdit"),
            new { projectId = 1620, projectFieldId = 7 }),
        Case<IProjectFieldUriLocator>(l => l.GetCreateVariantUri(FieldId),
            ExpectedEndpoint.ActionOf<GameFieldController>(nameof(GameFieldController.CreateValue)),
            new { projectId = 1620, projectFieldId = 7 }),
        Case<IProjectFieldUriLocator>(l => l.GetEditVariantUri(VariantId),
            ExpectedEndpoint.ActionOf<GameFieldController>(nameof(GameFieldController.EditValue)),
            new { projectId = 1620, projectFieldId = 7, valueId = 3 }),
        Case<IProjectFieldUriLocator>(l => l.GetFieldSettingsUri(ProjectId),
            ExpectedEndpoint.ActionOf<GameController>(nameof(GameController.Edit)),
            new { projectId = 1620 },
            fragment: "#settings-fields"),
        Case<IProjectFieldUriLocator>(l => l.GetContactSettingsUri(ProjectId),
            ExpectedEndpoint.ActionOf<GameController>(nameof(GameController.Edit)),
            new { projectId = 1620 },
            fragment: "#settings-contacts"),
    ];

    private static readonly LocatorCase[] ProjectCases =
    [
        Case<IProjectUriLocator>(l => l.GetMyClaimUri(ProjectId),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.MyClaim)),
            new { projectId = 1620 }),
        Case<IProjectUriLocator>(l => l.GetAddClaimUri(ProjectId),
            ExpectedEndpoint.ActionOf<ClaimController>(nameof(ClaimController.AddForGroup)),
            new { projectId = 1620, characterGroupId = (int?)null }),
        Case<IProjectUriLocator>(l => l.GetCreatePlotUri(ProjectId),
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.Create)),
            new { projectId = 1620 }),
        Case<IProjectUriLocator>(l => l.GetRolesListUri(ProjectId),
            ExpectedEndpoint.ActionOf<GameGroupsController>(nameof(GameGroupsController.Index)),
            new { projectId = 1620, characterGroupId = (int?)null }),
        Case<IProjectUriLocator>(l => l.GetCaptainCabinetUri(ProjectId),
            ExpectedEndpoint.PageAt("/GamePages/CaptainCabinet"),
            new { projectId = 1620 }),
        Case<IProjectUriLocator>(l => l.GetUnblockUri(ProjectId),
            ExpectedEndpoint.ActionOf<GameController>(nameof(GameController.Unblock)),
            new { projectId = 1620 }),
        Case<IProjectUriLocator>(l => l.GetCreateCharacterUri(ProjectId),
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Create)),
            new { projectId = 1620, characterGroupId = (int?)null }),

        Case<IProjectUriLocator>(l => l.GetMassMailUri(ProjectId, ClaimIds(DenseIds)),
            ExpectedEndpoint.ActionOf<MassMailController>(nameof(MassMailController.ForClaims)),
            new { projectId = 1620, claimIds = Compressed(DenseIds) },
            variant: "диапазон"),
        Case<IProjectUriLocator>(l => l.GetMassMailUri(ProjectId, ClaimIds(SparseIds)),
            ExpectedEndpoint.ActionOf<MassMailController>(nameof(MassMailController.ForClaims)),
            new { projectId = 1620, claimIds = Compressed(SparseIds) },
            variant: "с запятой"),
        Case<IProjectUriLocator>(l => l.GetPrintCharactersUri(ProjectId, CharacterIds(SparseIds)),
            ExpectedEndpoint.ActionOf<PrintController>(nameof(PrintController.CharacterList)),
            new { projectId = 1620, characterIds = Compressed(SparseIds) }),
        Case<IProjectUriLocator>(l => l.GetPrintBadgesUri(ProjectId, CharacterIds(SparseIds)),
            ExpectedEndpoint.ActionOf<PrintController>(nameof(PrintController.Badges)),
            new { projectId = 1620, characterIds = Compressed(SparseIds), badgeTemplateId = (int?)null }),
        Case<IProjectUriLocator>(l => l.GetPrintHandoutUri(ProjectId, CharacterIds(SparseIds)),
            ExpectedEndpoint.ActionOf<PrintController>(nameof(PrintController.HandoutOnly)),
            new { projectId = 1620, characterIds = Compressed(SparseIds) }),
        Case<IProjectUriLocator>(l => l.GetPrintStickersUri(ProjectId, CharacterIds(SparseIds)),
            ExpectedEndpoint.ActionOf<PrintController>(nameof(PrintController.Stickers)),
            new { projectId = 1620, characterIds = Compressed(SparseIds) }),

        Case<IProjectUriLocator>(l => l.GetRoleGridEditUri(RolesListId),
            ExpectedEndpoint.PageAt("/GamePages/ProjectRolesListEdit"),
            new { projectId = 1620, id = 77 }),
        Case<IProjectUriLocator>(l => l.GetRoleGridPrintUri(RolesListId),
            ExpectedEndpoint.PageAt("/GamePages/RoleGridPrint"),
            new { projectId = 1620, id = 77 }),

        Case<IProjectUriLocator>(l => l.GetClassicRoleGridPrintUri(ProjectId, GroupId, true),
            ExpectedEndpoint.PageAt("/GamePages/ClassicRoleGridPrint"),
            new { projectId = 1620, characterGroupId = 43014, hotOnly = true },
            variant: "группа, только горячие"),
        Case<IProjectUriLocator>(l => l.GetClassicRoleGridPrintUri(ProjectId, GroupId, false),
            ExpectedEndpoint.PageAt("/GamePages/ClassicRoleGridPrint"),
            new { projectId = 1620, characterGroupId = 43014, hotOnly = (bool?)null },
            variant: "группа"),
        Case<IProjectUriLocator>(l => l.GetClassicRoleGridPrintUri(ProjectId, null, true),
            ExpectedEndpoint.PageAt("/GamePages/ClassicRoleGridPrint"),
            new { projectId = 1620, characterGroupId = (int?)null, hotOnly = true },
            variant: "весь проект, только горячие"),
        Case<IProjectUriLocator>(l => l.GetClassicRoleGridPrintUri(ProjectId, null, false),
            ExpectedEndpoint.PageAt("/GamePages/ClassicRoleGridPrint"),
            new { projectId = 1620, characterGroupId = (int?)null, hotOnly = (bool?)null },
            variant: "весь проект"),
    ];

    private static ClaimIdentification[] ClaimIds(int[] ids) => [.. ids.Select(id => new ClaimIdentification(ProjectId, id))];

    private static CharacterIdentification[] CharacterIds(int[] ids) => [.. ids.Select(id => new CharacterIdentification(ProjectId, id))];

    private static string Compressed(int[] ids) => new CompressedIntList(ids).ToString();
}
