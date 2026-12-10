using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Interfaces;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Accommodation;
using JoinRpg.Web.Comments;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.Plots;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Projects;
using JoinRpg.Web.ProjectMasterTools.Badges;
using JoinRpg.Web.ProjectMasterTools.Finance;
using JoinRpg.Web.Schedule;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Infrastructure;

internal class UriServiceImpl(
    IHttpContextAccessor httpContextAccessor,
    LinkGenerator linkGenerator,
    IOptions<NotificationsOptions> notificationOptions) : IUriService,
    IUriLocator<UserLinkViewModel>,
    IUriLocator<CharacterLinkSlimViewModel>,
    IUriLocator<ProjectIdentification>,
    IProjectUriLocator,
    ICharacterUriLocator,
    IScheduleUriLocator,
    IPlotUriLocator,
    IAccommodationUriLocator,
    ICharacterGroupUriLocator,
    IProjectFieldUriLocator,
    IUriLocator<PlotFolderIdentification>,
    IUriLocator<ClaimIdentification>,
    IUriLocator<ClaimCommentIdentification>,
    IUriLocator<ForumThreadIdentification>,
    IUriLocator<CharacterIdentification>,
    IUriLocator<CharacterGroupIdentification>,
    IUriLocator<PlotElementIdentification>,
    IUriLocator<PlotVersionIdentification>,
    IUriLocator<ProjectFieldIdentification>,
    IUriLocator<ProjectFieldVariantIdentification>,
    IUriLocator<PaymentTypeIdentification>,
    IUriLocator<ProjectMasterIdentification>,
    IUriLocator<FinanceOperationIdentification>,
    IUriLocator<MoneyTransferIdentification>,
    IUriLocator<ExpenseIdentification>,
    IUriLocator<ExpenseCategoryIdentification>,
    IUriLocator<ForumCommentIdentification>,
    IUriLocator<ProjectRolesListIdentification>,
    IUriLocator<ProjectBadgeTemplateIdentification>,
    IBadgeTemplateUriLocator,
    IFinanceSettingsUriLocator,
    IUriLocator<AccommodationTypeIdentification>,
    IUriLocator<AccommodationRequestIdentification>,
    IUriLocator<AccommodationRoomIdentification>,
    IUriLocator<RoomCategoryIdentification>,
    IUriLocator<AccommodationInviteIdentification>,
    IUriLocator<AccommodationGroupIdentification>,
    IUriLocator<MyClaimInProjectIdentification>,
    ICommentUriLocator,
    IExpensesUriLocator,
    INotificationEntityLinkRenderer
{
    public Uri GetUri(ILinkable linkable)
    {
        ArgumentNullException.ThrowIfNull(linkable);

        var linkType = linkable.LinkType;
        var projectId = linkable.ProjectId;
        var identification = linkable.Identification;

        var link = linkType switch
        {
            LinkType.ResultUser => linkGenerator.GetPathByAction("Details",
                                "User",
                                new { UserId = identification }),
            LinkType.ResultCharacterGroup => linkGenerator.GetPathByAction("Details",
                                "GameGroups",
                                new { CharacterGroupId = identification, ProjectId = projectId }),
            LinkType.ResultCharacter => linkGenerator.GetPathByAction("Details",
                                "Character",
                                new { CharacterId = identification, ProjectId = projectId }),
            LinkType.Claim => linkGenerator.GetPathByAction("Edit",
                                "Claim",
                                new { ProjectId = projectId, ClaimId = identification }),
            LinkType.Plot => linkGenerator.GetPathByAction("Edit",
                                "Plot",
                                new { PlotFolderId = identification, ProjectId = projectId }),
            LinkType.Comment => linkGenerator.GetPathByAction("ToComment",
                                "DiscussionRedirect",
                                new { ProjectId = projectId, CommentId = identification }),
            LinkType.CommentDiscussion => linkGenerator.GetPathByAction("ToDiscussion",
                                "DiscussionRedirect",
                                new { ProjectId = projectId, CommentDiscussionId = identification }),
            LinkType.Project => linkGenerator.GetPathByAction("Details", "Game", new { ProjectId = projectId }),

            LinkType.PaymentSuccess when linkable is ILinkableClaim lc =>
                                linkGenerator.GetPathByAction("ClaimPaymentSuccess", "Payments", new { projectId, claimId = lc.ClaimId }),

            LinkType.PaymentFail when linkable is ILinkableClaim lc
                                => linkGenerator.GetPathByAction("ClaimPaymentFail", "Payments", new { projectId, claimId = lc.ClaimId }),

            LinkType.PaymentUpdate when linkable is ILinkablePayment lp
                                => linkGenerator.GetPathByAction("UpdateClaimPayment", "Payments", new { projectId = lp.ProjectId, claimId = lp.ClaimId, orderId = lp.OperationId }),
            _ => throw new ArgumentOutOfRangeException(nameof(linkType)),
        };

        if (link is null)
        {
            throw new InvalidOperationException($"Failed to create link to {linkable}");
        }
        Uri baseDomain = GetBaseDomain();

        return new Uri(baseDomain, link);
    }

    private Uri GetBaseDomain()
    {
        Uri baseDomain;
        if (httpContextAccessor.HttpContext?.Request is HttpRequest request)
        {
            // внутри веб реквеста, берем схему и хост из него
            baseDomain = new Uri($"{request.Scheme}://{request.Host}");
        }
        else
        {
            // Берем из настроек
            baseDomain = notificationOptions.Value.BaseDomain;
        }

        return baseDomain;
    }

    public string Get(ILinkable link) => GetUri(link).AbsoluteUri;

    // У скрытого пользователя (ViewMode.Hide) UserId == null — профиля у такой ссылки нет,
    // и компонент UserLink в этом режиме url не запрашивает.
    Uri IUriLocator<UserLinkViewModel>.GetUri(UserLinkViewModel target) =>
        target.UserId is { } userId
            ? GetUri(new Linkable(LinkType.ResultUser, ProjectId: null, Identification: userId.Value.ToString()))
            : throw new InvalidOperationException("Should not have url of hidden");
    Uri IUriLocator<CharacterLinkSlimViewModel>.GetUri(CharacterLinkSlimViewModel target)
        => GetUri(new Linkable(target.CharacterId));
    public Uri GetUri(ProjectIdentification target) => GetUri(new Linkable(target));
    public Uri GetUri(MyClaimInProjectIdentification target) => ((IProjectUriLocator)this).GetMyClaimUri(target.ProjectId);
    Uri IProjectUriLocator.GetMyClaimUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("MyClaim", "Claim", new { ProjectId = projectId.Value }));
    Uri IProjectUriLocator.GetAddClaimUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("AddForGroup", "Claim", new { ProjectId = projectId.Value }));
    public Uri GetDetailsUri(CharacterIdentification characterId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Details", "Character", new { CharacterId = characterId.CharacterId, ProjectId = characterId.ProjectId.Value }));
    public Uri GetAddClaimUri(CharacterIdentification characterId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("AddForCharacter", "Claim", new { CharacterId = characterId.CharacterId, ProjectId = characterId.ProjectId.Value }));
    public Uri GetEditUri(CharacterIdentification characterId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "Character", new { CharacterId = characterId.CharacterId, ProjectId = characterId.ProjectId.Value }));
    Uri IScheduleUriLocator.GetScheduleUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Index", "ShowSchedule", new { ProjectId = projectId.Value }));
    Uri IScheduleUriLocator.GetIcalUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Ical", "ShowSchedule", new { ProjectId = projectId.Value }));
    Uri IScheduleUriLocator.GetFullScreenUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("FullScreen", "ShowSchedule", new { ProjectId = projectId.Value }));
    Uri IAccommodationUriLocator.GetRoomTypesListUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Index", "AccommodationType", new { ProjectId = projectId.Value }));
    Uri IAccommodationUriLocator.GetAddRoomTypeUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("AddRoomType", "AccommodationType", new { ProjectId = projectId.Value }));
    Uri IAccommodationUriLocator.GetEditRoomTypeUri(AccommodationTypeIdentification roomTypeId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("EditRoomType", "AccommodationType", new { ProjectId = roomTypeId.ProjectId.Value, RoomTypeId = roomTypeId.AccommodationTypeId }));
    Uri IAccommodationUriLocator.GetRoomTypeDetailsUri(AccommodationTypeIdentification roomTypeId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("RoomTypeDetails", "AccommodationType", new { ProjectId = roomTypeId.ProjectId.Value, RoomTypeId = roomTypeId.AccommodationTypeId }));
    Uri IAccommodationUriLocator.GetAccommodationReportExcelUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("MainReport", "AccommodationPrint", new { ProjectId = projectId.Value, Export = "xlsx" }));
    Uri IAccommodationUriLocator.GetRoomTypeClaimListUri(AccommodationTypeIdentification roomTypeId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("ListForRoomType", "ClaimList", new { ProjectId = roomTypeId.ProjectId.Value, RoomTypeId = roomTypeId.AccommodationTypeId }));
    Uri IAccommodationUriLocator.GetClaimsWithoutRoomTypeListUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("ListWithoutRoomType", "ClaimList", new { ProjectId = projectId.Value }));
    Uri IProjectUriLocator.GetCreatePlotUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Create", "Plot", new { ProjectId = projectId.Value }));
    public Uri GetUri(PlotFolderIdentification target) => GetUri(new Linkable(target));
    Uri IProjectUriLocator.GetRolesListUri(ProjectIdentification projectId) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Index", "GameGroups", new { ProjectId = projectId.Value }));
    public Uri GetUri(ClaimIdentification target) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "Claim", new { ProjectId = target.ProjectId.Value, target.ClaimId }));

    public Uri GetUri(ForumThreadIdentification target) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("ViewThread", "Forum", new { ProjectId = target.ProjectId.Value, ForumThreadId = target.ThreadId }));

    public Uri GetUri(ClaimCommentIdentification target) =>
        new(GetUri(target.ClaimId).AbsoluteUri + $"#comment{target.CommentId}");
    Uri IProjectUriLocator.GetCaptainCabinetUri(ProjectIdentification projectId) => new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/CaptainCabinet", values: new { ProjectId = projectId.Value }));
    Uri IProjectUriLocator.GetCreateCharacterUri(ProjectIdentification projectId) => new(GetBaseDomain(), linkGenerator.GetPathByAction("Create", "Character", new { ProjectId = projectId.Value }));
    Uri IProjectUriLocator.GetMassMailUri(ProjectIdentification projectId, IReadOnlyCollection<ClaimIdentification> claimIds) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ForClaims", "MassMail", new { ProjectId = projectId.Value, ClaimIds = new CompressedIntList(claimIds).ToString() }));
    Uri IProjectUriLocator.GetPrintCharactersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("CharacterList", "Print", new { ProjectId = projectId.Value, CharacterIds = new CompressedIntList(characterIds).ToString() }));
    Uri IProjectUriLocator.GetPrintBadgesUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Badges", "Print", new { ProjectId = projectId.Value, CharacterIds = new CompressedIntList(characterIds).ToString() }));
    Uri IProjectUriLocator.GetPrintHandoutUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("HandoutOnly", "Print", new { ProjectId = projectId.Value, CharacterIds = new CompressedIntList(characterIds).ToString() }));
    Uri IProjectUriLocator.GetPrintStickersUri(ProjectIdentification projectId, IReadOnlyCollection<CharacterIdentification> characterIds) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Stickers", "Print", new { ProjectId = projectId.Value, CharacterIds = new CompressedIntList(characterIds).ToString() }));

    Uri IProjectUriLocator.GetRoleGridEditUri(ProjectRolesListIdentification rolesListId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/ProjectRolesListEdit",
            values: new { ProjectId = rolesListId.ProjectId.Value, Id = rolesListId.ProjectRolesListId }));

    Uri IProjectUriLocator.GetRoleGridPrintUri(ProjectRolesListIdentification rolesListId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/RoleGridPrint",
            values: new { ProjectId = rolesListId.ProjectId.Value, Id = rolesListId.ProjectRolesListId }));

    Uri IProjectUriLocator.GetClassicRoleGridPrintUri(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/ClassicRoleGridPrint",
            values: new { ProjectId = projectId.Value, CharacterGroupId = groupId?.CharacterGroupId, HotOnly = hotOnly ? true : (bool?)null }));

    public Uri GetUri(CharacterIdentification target) => GetUri(new Linkable(target));

    public Uri GetUri(CharacterGroupIdentification target) => GetUri(new Linkable(target));

    public Uri GetUri(PlotElementIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("EditElement", "Plot", new { ProjectId = target.ProjectId.Value, elementId = target }));

    public Uri GetUri(PlotVersionIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ShowElementVersion", "Plot",
            new { ProjectId = target.ProjectId.Value, target.PlotFolderId.PlotFolderId, target.PlotElementId.PlotElementId, Version = target.Version }));

    Uri IPlotUriLocator.GetElementInFolderUri(PlotElementIdentification elementId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "Plot",
            new { ProjectId = elementId.ProjectId.Value, elementId.PlotFolderId.PlotFolderId },
            fragment: new FragmentString("#" + PlotElementAnchor.For(elementId))));

    Uri IPlotUriLocator.GetEditElementUri(PlotElementIdentification elementId) => GetUri(elementId);

    Uri IPlotUriLocator.GetCopyElementUri(PlotElementIdentification elementId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("CreateElement", "Plot",
            new { ProjectId = elementId.ProjectId.Value, elementId.PlotFolderId.PlotFolderId, copyFrom = elementId }));

    Uri IPlotUriLocator.GetVersionUri(PlotVersionIdentification versionId) => GetUri(versionId);

    Uri IPlotUriLocator.GetPrintVersionUri(PlotVersionIdentification versionId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ShowElementVersion", "Plot",
            new { ProjectId = versionId.ProjectId.Value, versionId.PlotFolderId.PlotFolderId, versionId.PlotElementId.PlotElementId, versionId.Version, PrintMode = true }));

    Uri ICommentUriLocator.GetCreateCommentUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("CreateComment", "Forum", new { ProjectId = projectId.Value }));

    Uri ICommentUriLocator.GetConcealCommentUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ConcealComment", "Forum", new { ProjectId = projectId.Value }));

    Uri ICommentUriLocator.GetCommentUri(ProjectIdentification projectId, CommentId commentId) =>
        GetUri(new Linkable(LinkType.Comment, projectId.Value, commentId.Value.ToString()));

    public Uri GetUri(ProjectFieldIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "GameField", new { ProjectId = target.ProjectId.Value, target.ProjectFieldId }));

    public Uri GetUri(ProjectFieldVariantIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("EditValue", "GameField",
            new { ProjectId = target.ProjectId.Value, target.FieldId.ProjectFieldId, valueId = target.ProjectFieldVariantId }));

    public Uri GetUri(ProjectMasterIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "Acl", new { ProjectId = target.ProjectId.Value, userId = target.UserId }));

    // Отдельной страницы у метода оплаты больше нет — ведём к панели методов на настройках финансов.
    public Uri GetUri(PaymentTypeIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Setup", "Finances", new { ProjectId = target.ProjectId.Value }) + $"#{FinancePaymentTypesPanel.AnchorId}");

    public Uri GetUri(FinanceOperationIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ToFinanceOperation", "DiscussionRedirect",
            new { ProjectId = target.ProjectId.Value, target.FinanceOperationId }));

    // Отдельной страницы у перевода нет — ведём на сводку по деньгам, где список переводов.
    public Uri GetUri(MoneyTransferIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("MoneySummary", "Finances", new { ProjectId = target.ProjectId.Value }));

    // Страница расходов проекта появляется в этом же стеке (PR5); пока ссылку на расход
    // не строит ни один UI, так что битого пути в рантайме не возникнет.
    public Uri GetUri(ExpenseIdentification target) => GetExpensesUri(target.ProjectId);

    public Uri GetUri(ExpenseCategoryIdentification target) => GetExpensesUri(target.ProjectId);

    private Uri GetExpensesUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/Expenses", values: new { ProjectId = projectId.Value }));

    Uri IExpensesUriLocator.GetExpensesUri(ProjectIdentification projectId) => GetExpensesUri(projectId);

    public Uri GetUri(ForumCommentIdentification target) =>
        new(GetUri(target.ThreadId).AbsoluteUri + $"#comment{target.CommentId}");

    public Uri GetUri(ProjectRolesListIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/ProjectRoleListView",
            values: new { ProjectId = target.ProjectId.Value, Id = target.ProjectRolesListId }));

    public Uri GetUri(ProjectBadgeTemplateIdentification target) => ((IBadgeTemplateUriLocator)this).GetEditUri(target);

    Uri IFinanceSettingsUriLocator.GetMasterSummaryExportUri(ProjectIdentification projectId, string token) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("SummaryByMaster", "Finances", new { ProjectId = projectId.Value, token }));

    Uri IBadgeTemplateUriLocator.GetListUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/BadgeTemplates", values: new { ProjectId = projectId.Value }));

    Uri IBadgeTemplateUriLocator.GetCreateUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/BadgeTemplateEdit", values: new { ProjectId = projectId.Value }));

    Uri IBadgeTemplateUriLocator.GetEditUri(ProjectBadgeTemplateIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/BadgeTemplateEdit",
            values: new { ProjectId = id.ProjectId.Value, BadgeTemplateId = id.ProjectBadgeTemplateId }));

    // Отдельной страницы у заявки на проживание и у приглашения нет — ведём на список комнат проекта.
    public Uri GetUri(AccommodationTypeIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationRequestIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationRoomIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(RoomCategoryIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationInviteIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationGroupIdentification target) => target.AsClaimId() switch
    {
        { } claimId => GetUri(claimId),
        null => GetRoomsUri(target.ProjectId),
    };

    private Uri GetRoomsUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Index", "AccommodationType", new { ProjectId = projectId.Value }));

    RenderedEntityLink? INotificationEntityLinkRenderer.RenderEntityLink(IProjectEntityId? entityReference)
    {
        // Поддерживаемые типы сущностей уведомлений. Остальные → null (ссылка не добавляется).
        (Uri? uri, string? name) = entityReference switch
        {
            ClaimCommentIdentification c => (GetUri(c), "комментарий"),
            ClaimIdentification c => (GetUri(c), "заявка"),
            ForumCommentIdentification c => (GetUri(c), "сообщение на форуме"),
            ForumThreadIdentification t => (GetUri(t), "обсуждение"),
            FinanceOperationIdentification f => (GetUri(f), "финансовая операция"),
            // Комнаты сознательно без ссылки: отдельной страницы у комнаты нет, а список комнат
            // открыт только мастерам — игрок, тоже получающий уведомление, упрётся в отказ.
            ProjectIdentification p => (GetUri(p), "проект"),
            MyClaimInProjectIdentification m => (GetUri(m), "ваша заявка"),
            _ => (null, null),
        };

        return uri is not null && name is not null
            ? new RenderedEntityLink(
                Markdown: new MarkdownString($"Подробнее: [{name}]({uri})"),
                PlainText: $"Подробнее: {name}: {uri}")
            : null;
    }

    Uri ICharacterGroupUriLocator.GetClaimListUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ListForGroup", "ClaimList",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetDiscussingClaimListUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("DiscussingForGroup", "ClaimList",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetCharacterListUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ByGroup", "CharacterList",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetReportUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByPage("/GamePages/GroupReportView",
            values: new { ProjectId = id.ProjectId.Value, characterGroupId = id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetSubscribeUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("EditForGroup", "GameSubscribe",
            new { projectId = id.ProjectId.Value, characterGroupId = id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetEditUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "GameGroups",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetDeleteUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Delete", "GameGroups",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetCreateCharacterUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Create", "Character",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri ICharacterGroupUriLocator.GetAddGroupUri(CharacterGroupIdentification id) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("AddGroup", "GameGroups",
            new { ProjectId = id.ProjectId.Value, id.CharacterGroupId }));

    Uri IProjectFieldUriLocator.GetEditUri(ProjectFieldIdentification fieldId) => GetUri(fieldId);

    Uri IProjectFieldUriLocator.GetCreateVariantUri(ProjectFieldIdentification fieldId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("CreateValue", "GameField",
            new { ProjectId = fieldId.ProjectId.Value, fieldId.ProjectFieldId }));

    Uri IProjectFieldUriLocator.GetEditVariantUri(ProjectFieldVariantIdentification variantId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("EditValue", "GameField",
            new { ProjectId = variantId.FieldId.ProjectId.Value, projectFieldId = variantId.FieldId.ProjectFieldId, valueId = variantId.ProjectFieldVariantId }));

    Uri IProjectFieldUriLocator.GetFieldSettingsUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "Game", new { ProjectId = projectId.Value },
            fragment: new FragmentString("#settings-fields")));

    Uri IProjectFieldUriLocator.GetContactSettingsUri(ProjectIdentification projectId) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("Edit", "Game", new { ProjectId = projectId.Value },
            fragment: new FragmentString("#settings-contacts")));

    private record Linkable(LinkType LinkType, int? ProjectId, string? Identification) : ILinkable
    {
        public Linkable(LinkType linkType, IProjectEntityId projectEntityId) : this(linkType, projectEntityId.ProjectId, projectEntityId.Id.ToString())
        {

        }

        public Linkable(CharacterIdentification id) : this(LinkType.ResultCharacter, id) { }

        public Linkable(ProjectIdentification id) : this(LinkType.Project, id.Value, Identification: null) { }

        public Linkable(CharacterGroupIdentification id) : this(LinkType.ResultCharacterGroup, id) { }

        public Linkable(PlotFolderIdentification id) : this(LinkType.Plot, id) { }
    }
}
