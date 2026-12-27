using System.Globalization;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Finances.Payments;
using JoinRpg.Web.ProjectCommon.Projects;
using JoinRpg.Web.UriLocators;

namespace JoinRpg.Portal.Infrastructure;

/// <summary>
/// Серверный API ссылок поверх общего <see cref="UriLocator"/> (ADR032): <see cref="IUriService"/>
/// переводит <see cref="ILinkable"/> в вызов локатора по <see cref="LinkType"/>, а
/// <see cref="INotificationEntityLinkRenderer"/> — сущность уведомления в ссылку «Подробнее».
/// </summary>
/// <remarks>
/// <para>
/// Сам ссылок не строит: все адреса — у локатора, и их проверяет тест маршрутов. Ветки
/// <see cref="LinkType"/> проверяет <c>UriServiceLinkableRouteTests</c> — случай на каждое значение.
/// </para>
/// <para>
/// Интерфейсы, которые реализует <see cref="UriLocator"/>, здесь реализовывать нельзя: этот класс
/// регистрируется в Autofac после <c>AddUriLocator()</c> и молча перекрыл бы их. Локаторы приходят
/// зависимостями.
/// </para>
/// </remarks>
internal class UriServiceImpl(
    IUriLocator<UserIdentification> userLocator,
    IUriLocator<CharacterGroupIdentification> characterGroupLocator,
    IUriLocator<CharacterIdentification> characterLocator,
    IUriLocator<ClaimIdentification> claimLocator,
    IUriLocator<PlotFolderIdentification> plotFolderLocator,
    IUriLocator<ProjectIdentification> projectLocator,
    IUriLocator<FinanceOperationIdentification> financeOperationLocator,
    IProjectUriLocator projectUriLocator,
    IUriLocator<ClaimCommentIdentification> claimCommentLocator,
    IUriLocator<ForumCommentIdentification> forumCommentLocator,
    IUriLocator<ForumThreadIdentification> forumThreadLocator,
    IUriLocator<ProjectCommentIdentification> projectCommentLocator,
    IUriLocator<ProjectDiscussionIdentification> projectDiscussionLocator,
    IClaimPaymentUriLocator claimPaymentLocator) : IUriService,
    INotificationEntityLinkRenderer
{
    public Uri GetUri(ILinkable linkable)
    {
        ArgumentNullException.ThrowIfNull(linkable);

        return linkable.LinkType switch
        {
            LinkType.ResultUser => userLocator.GetUri(new UserIdentification(EntityId(linkable))),
            LinkType.ResultCharacterGroup => characterGroupLocator.GetUri(new CharacterGroupIdentification(Project(linkable), EntityId(linkable))),
            LinkType.ResultCharacter => characterLocator.GetUri(new CharacterIdentification(Project(linkable), EntityId(linkable))),
            LinkType.Claim => claimLocator.GetUri(new ClaimIdentification(Project(linkable), EntityId(linkable))),
            LinkType.Plot => plotFolderLocator.GetUri(new PlotFolderIdentification(Project(linkable), EntityId(linkable))),
            LinkType.Comment => projectCommentLocator.GetUri(new ProjectCommentIdentification(Project(linkable), EntityId(linkable))),
            LinkType.Project => projectLocator.GetUri(Project(linkable)),
            LinkType.CommentDiscussion => projectDiscussionLocator.GetUri(new ProjectDiscussionIdentification(Project(linkable), EntityId(linkable))),
            LinkType.PaymentSuccess when linkable is ILinkableClaim lc
                => claimPaymentLocator.GetPaymentSuccessUri(new ClaimIdentification(Project(linkable), lc.ClaimId)),
            LinkType.PaymentFail when linkable is ILinkableClaim lc
                => claimPaymentLocator.GetPaymentFailUri(new ClaimIdentification(Project(linkable), lc.ClaimId)),
            LinkType.PaymentUpdate when linkable is ILinkablePayment lp
                => claimPaymentLocator.GetUpdatePaymentUri(
                    new FinanceOperationIdentification(new ClaimIdentification(Project(linkable), lp.ClaimId), lp.OperationId)),
            _ => throw new ArgumentOutOfRangeException(nameof(linkable), linkable.LinkType, $"Failed to create link to {linkable}"),
        };
    }

    private static ProjectIdentification Project(ILinkable linkable)
        => new(linkable.ProjectId ?? throw new InvalidOperationException($"Failed to create link to {linkable}"));

    private static int EntityId(ILinkable linkable)
        => int.Parse(linkable.Identification ?? throw new InvalidOperationException($"Failed to create link to {linkable}"), CultureInfo.InvariantCulture);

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
