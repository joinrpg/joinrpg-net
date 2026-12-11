using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata.Badges;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Comments;
using JoinRpg.Web.ProjectCommon.Projects;
using JoinRpg.Web.ProjectMasterTools.Badges;
using JoinRpg.Web.ProjectMasterTools.Finance;
using JoinRpg.Web.UriLocators;

namespace JoinRpg.Portal.Infrastructure;

/// <summary>
/// Серверные локаторы, ещё не перенесённые в общий <see cref="UriLocator"/> (ADR032, PR 3–7).
/// </summary>
/// <remarks>
/// Интерфейсы, которые реализует <see cref="UriLocator"/>, здесь реализовывать нельзя: этот класс
/// регистрируется в Autofac после <c>AddUriLocator()</c> и молча перекрыл бы их. Где ссылка
/// строится через перенесённый локатор, он приходит зависимостью.
/// </remarks>
internal class UriServiceImpl(
    IBaseUriProvider baseUriProvider,
    LinkGenerator linkGenerator,
    IUriLocator<ClaimIdentification> claimLocator,
    IUriLocator<ProjectIdentification> projectLocator,
    IProjectUriLocator projectUriLocator,
    IBadgeTemplateUriLocator badgeTemplateUriLocator) : IUriService,
    IUriLocator<ClaimCommentIdentification>,
    IUriLocator<ForumThreadIdentification>,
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
    IUriLocator<ProjectBadgeTemplateIdentification>,
    IUriLocator<AccommodationTypeIdentification>,
    IUriLocator<AccommodationRequestIdentification>,
    IUriLocator<AccommodationRoomIdentification>,
    IUriLocator<RoomCategoryIdentification>,
    IUriLocator<AccommodationInviteIdentification>,
    IUriLocator<AccommodationGroupIdentification>,
    IUriLocator<MyClaimInProjectIdentification>,
    ICommentUriLocator,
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

        return new Uri(GetBaseDomain(), link);
    }

    private Uri GetBaseDomain() => baseUriProvider.BaseUri;

    public string Get(ILinkable link) => GetUri(link).AbsoluteUri;

    public Uri GetUri(MyClaimInProjectIdentification target) => projectUriLocator.GetMyClaimUri(target.ProjectId);

    public Uri GetUri(ForumThreadIdentification target) => new Uri(GetBaseDomain(), linkGenerator.GetPathByAction("ViewThread", "Forum", new { ProjectId = target.ProjectId.Value, ForumThreadId = target.ThreadId }));

    public Uri GetUri(ClaimCommentIdentification target) =>
        new(claimLocator.GetUri(target.ClaimId).AbsoluteUri + $"#comment{target.CommentId}");

    public Uri GetUri(PlotElementIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("EditElement", "Plot", new { ProjectId = target.ProjectId.Value, elementId = target }));

    public Uri GetUri(PlotVersionIdentification target) =>
        new(GetBaseDomain(), linkGenerator.GetPathByAction("ShowElementVersion", "Plot",
            new { ProjectId = target.ProjectId.Value, target.PlotFolderId.PlotFolderId, target.PlotElementId.PlotElementId, Version = target.Version }));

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

    public Uri GetUri(ForumCommentIdentification target) =>
        new(GetUri(target.ThreadId).AbsoluteUri + $"#comment{target.CommentId}");

    public Uri GetUri(ProjectBadgeTemplateIdentification target) => badgeTemplateUriLocator.GetEditUri(target);

    // Отдельной страницы у заявки на проживание и у приглашения нет — ведём на список комнат проекта.
    public Uri GetUri(AccommodationTypeIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationRequestIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationRoomIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(RoomCategoryIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationInviteIdentification target) => GetRoomsUri(target.ProjectId);

    public Uri GetUri(AccommodationGroupIdentification target) => target.AsClaimId() switch
    {
        { } claimId => claimLocator.GetUri(claimId),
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
            ClaimIdentification c => (claimLocator.GetUri(c), "заявка"),
            ForumCommentIdentification c => (GetUri(c), "сообщение на форуме"),
            ForumThreadIdentification t => (GetUri(t), "обсуждение"),
            FinanceOperationIdentification f => (GetUri(f), "финансовая операция"),
            // Комнаты сознательно без ссылки: отдельной страницы у комнаты нет, а список комнат
            // открыт только мастерам — игрок, тоже получающий уведомление, упрётся в отказ.
            ProjectIdentification p => (projectLocator.GetUri(p), "проект"),
            MyClaimInProjectIdentification m => (GetUri(m), "ваша заявка"),
            _ => (null, null),
        };

        return uri is not null && name is not null
            ? new RenderedEntityLink(
                Markdown: new MarkdownString($"Подробнее: [{name}]({uri})"),
                PlainText: $"Подробнее: {name}: {uri}")
            : null;
    }

    private record Linkable(LinkType LinkType, int? ProjectId, string? Identification) : ILinkable;
}
