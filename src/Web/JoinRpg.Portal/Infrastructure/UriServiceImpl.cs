using System.Globalization;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Comments;
using JoinRpg.Web.ProjectCommon.Projects;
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
    IUriLocator<FinanceOperationIdentification> financeOperationLocator,
    IProjectUriLocator projectUriLocator,
    IUriLocator<ClaimCommentIdentification> claimCommentLocator,
    IUriLocator<ForumCommentIdentification> forumCommentLocator,
    IUriLocator<ForumThreadIdentification> forumThreadLocator,
    ICommentUriLocator commentUriLocator) : IUriService,
    INotificationEntityLinkRenderer
{
    public Uri GetUri(ILinkable linkable)
    {
        ArgumentNullException.ThrowIfNull(linkable);

        var linkType = linkable.LinkType;
        var projectId = linkable.ProjectId;
        var identification = linkable.Identification;

        if (linkType == LinkType.Comment)
        {
            return commentUriLocator.GetCommentUri(
                new ProjectIdentification(projectId ?? throw new InvalidOperationException($"Failed to create link to {linkable}")),
                new CommentId(int.Parse(identification ?? throw new InvalidOperationException($"Failed to create link to {linkable}"), CultureInfo.InvariantCulture)));
        }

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

    RenderedEntityLink? INotificationEntityLinkRenderer.RenderEntityLink(IProjectEntityId? entityReference)
    {
        // Поддерживаемые типы сущностей уведомлений. Остальные → null (ссылка не добавляется).
        (Uri? uri, string? name) = entityReference switch
        {
            ClaimCommentIdentification c => (claimCommentLocator.GetUri(c), "комментарий"),
            ClaimIdentification c => (claimLocator.GetUri(c), "заявка"),
            ForumCommentIdentification c => (forumCommentLocator.GetUri(c), "сообщение на форуме"),
            ForumThreadIdentification t => (forumThreadLocator.GetUri(t), "обсуждение"),
            FinanceOperationIdentification f => (financeOperationLocator.GetUri(f), "финансовая операция"),
            // Комнаты сознательно без ссылки: отдельной страницы у комнаты нет, а список комнат
            // открыт только мастерам — игрок, тоже получающий уведомление, упрётся в отказ.
            ProjectIdentification p => (projectLocator.GetUri(p), "проект"),
            MyClaimInProjectIdentification m => (projectUriLocator.GetMyClaimUri(m.ProjectId), "ваша заявка"),
            _ => (null, null),
        };

        return uri is not null && name is not null
            ? new RenderedEntityLink(
                Markdown: new MarkdownString($"Подробнее: [{name}]({uri})"),
                PlainText: $"Подробнее: {name}: {uri}")
            : null;
    }
}
