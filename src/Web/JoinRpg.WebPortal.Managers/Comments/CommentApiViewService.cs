using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Comments;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.Comments;
using JoinRpg.Interfaces;
using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Comments;

/// <remarks>
/// Снимок берётся из репозитория напрямую, а не через <see cref="DiscussionViewService"/>: тот отмечает
/// обсуждение прочитанным, а чтение через API пометку «новое» у мастера на сайте снимать не должно.
/// </remarks>
internal class CommentApiViewService(
    ICommentDiscussionRepository discussionRepository,
    IUserRepository userRepository,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    ICommentDiscussionService commentDiscussionService
        ) : ICommentApiViewService
{
    public async Task<DiscussionComments?> GetCommentsOrDefault(
        ProjectIdentification projectId,
        CommentDiscussionId discussionId,
        int limit = ICommentApiViewService.MaxComments,
        CommentId? beforeCommentId = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, ICommentApiViewService.MaxComments);

        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var discussion = await discussionRepository.GetDiscussionOrDefault(discussionId);
        if (discussion is null || discussion.Owner.ProjectId != projectId)
        {
            return null;
        }

        // Граница — место комментария в ленте, а не сравнение id: лента упорядочена по времени, и у
        // восстановленных комментариев id больше, чем у более новых.
        var end = beforeCommentId is null ? discussion.Comments.Count : IndexOf(discussion, beforeCommentId);
        var start = Math.Max(0, end - limit);
        CommentInfo[] page = [.. discussion.Comments.Take(start..end)];

        var authors = await LoadAuthors(page);

        // Тема форума бывает скрыта от игроков целиком; у самих комментариев такой темы флаг этого не отражает.
        var ownerIsVisibleToPlayer = discussion.Owner is not ForumDiscussionOwner { IsVisibleToPlayer: false };

        return new DiscussionComments
        {
            DiscussionId = discussion.Id.Value,
            ClaimId = (discussion.Owner as ClaimDiscussionOwner)?.ClaimId.ClaimId,
            ForumThreadId = (discussion.Owner as ForumDiscussionOwner)?.ThreadId.ThreadId,
            TotalCount = discussion.Comments.Count,
            HasOlderComments = start > 0,
            Comments = [.. page.Select(comment => ToApiComment(comment, authors[comment.Author], ownerIsVisibleToPlayer))],
        };
    }

    public async Task<AddedComment?> AddCommentOrDefault(
        ProjectIdentification projectId,
        CommentDiscussionId discussionId,
        string text,
        bool isVisibleToPlayer,
        CommentId? parentCommentId,
        CommentApiSource source)
    {
        // Доменный сервис пустил бы и игрока на его заявке, поэтому мастера проверяем здесь.
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        _ = projectInfo.RequestMasterAccess(currentUserAccessor);

        var owner = await discussionRepository.GetOwnerOrDefault(discussionId);
        if (owner is null || owner.ProjectId != projectId)
        {
            return null;
        }

        // До пометки: с ней текст пустым уже не будет.
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FieldRequiredException(nameof(text));
        }

        var markedText = text.AppendItalicParagraph(GetMark(source));
        await commentDiscussionService.AddComment(discussionId, parentCommentId, isVisibleToPlayer, markedText);

        return new AddedComment
        {
            DiscussionId = discussionId.Value,
            ClaimId = (owner as ClaimDiscussionOwner)?.ClaimId.ClaimId,
            ForumThreadId = (owner as ForumDiscussionOwner)?.ThreadId.ThreadId,
            Text = markedText,
        };
    }

    private static string GetMark(CommentApiSource source) => source switch
    {
        CommentApiSource.Mcp => CommentApiMarks.Mcp,
        CommentApiSource.XGameApi => CommentApiMarks.XGameApi,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
    };

    private static int IndexOf(CommentDiscussionInfo discussion, CommentId commentId)
        => discussion.Comments.Index().Where(x => x.Item.Id == commentId).Select(x => (int?)x.Index).SingleOrDefault()
            ?? throw new JoinRpgEntityNotFoundException(commentId.Value, "Comment");

    private async Task<IReadOnlyDictionary<UserIdentification, UserInfoHeader>> LoadAuthors(CommentInfo[] comments)
    {
        if (comments.Length == 0)
        {
            return new Dictionary<UserIdentification, UserInfoHeader>();
        }

        var headers = await userRepository.GetRequiredUserInfoHeaders([.. comments.Select(comment => comment.Author).Distinct()]);
        return headers.ToDictionary(header => header.UserId);
    }

    private static DiscussionComment ToApiComment(CommentInfo comment, UserInfoHeader author, bool ownerIsVisibleToPlayer) => new()
    {
        CommentId = comment.Id.Value,
        ParentCommentId = comment.ParentCommentId?.Value,
        AuthorUserId = author.UserId.Value,
        AuthorDisplayName = author.DisplayName.DisplayName,
        IsCommentByPlayer = comment.IsCommentByPlayer,
        IsVisibleToPlayer = ownerIsVisibleToPlayer && comment.IsVisibleToPlayer,
        CreatedAt = comment.CreatedAt,
        Text = comment.Text?.Value,
        ExtraAction = comment.ExtraAction is { } action ? ToApiExtraAction(action) : null,
        Finance = comment.Finance is { } finance ? ToApiFinance(finance) : null,
    };

    private static CommentFinance ToApiFinance(CommentFinanceInfo finance) => new()
    {
        MoneyAmount = finance.MoneyAmount,
        OperationType = ToApiOperationType(finance.OperationType),
        State = ToApiOperationState(finance.State),
        // Мастер выбирает в форме календарный день, время и пояс в БД смысла не несут.
        OperationDate = DateOnly.FromDateTime(finance.OperationDate),
        LinkedClaimId = finance.LinkedClaim?.ClaimId,
    };

    // Отображение enum'ов — явное, по той же причине, что в ApiInfoBuilder.ToApiStatus.

    /// <remarks>
    /// У перевода денег доменные имена действия и операции противоположны: у отправителя действие
    /// <see cref="CommentExtraAction.TransferFrom"/>, а операция <see cref="FinanceOperationType.TransferTo"/>.
    /// В контракте оба названы по направлению денег относительно заявки.
    /// </remarks>
    internal static CommentExtraActionEnum ToApiExtraAction(CommentExtraAction action) => action switch
    {
        CommentExtraAction.ApproveFinance => CommentExtraActionEnum.ApproveFinance,
        CommentExtraAction.RejectFinance => CommentExtraActionEnum.RejectFinance,
        CommentExtraAction.ApproveByMaster => CommentExtraActionEnum.ApproveByMaster,
        CommentExtraAction.DeclineByMaster => CommentExtraActionEnum.DeclineByMaster,
        CommentExtraAction.RestoreByMaster => CommentExtraActionEnum.RestoreByMaster,
        CommentExtraAction.MoveByMaster => CommentExtraActionEnum.MoveByMaster,
        CommentExtraAction.DeclineByPlayer => CommentExtraActionEnum.DeclineByPlayer,
        CommentExtraAction.ChangeResponsible => CommentExtraActionEnum.ChangeResponsible,
        CommentExtraAction.NewClaim => CommentExtraActionEnum.NewClaim,
        CommentExtraAction.OnHoldByMaster => CommentExtraActionEnum.OnHoldByMaster,
        CommentExtraAction.FeeChanged => CommentExtraActionEnum.FeeChanged,
        CommentExtraAction.CheckedIn => CommentExtraActionEnum.CheckedIn,
        CommentExtraAction.SecondRole => CommentExtraActionEnum.SecondRole,
        CommentExtraAction.OutOfGame => CommentExtraActionEnum.OutOfGame,
        CommentExtraAction.RequestPreferential => CommentExtraActionEnum.RequestPreferential,
        CommentExtraAction.PaidFee => CommentExtraActionEnum.PaidFee,
        CommentExtraAction.RefundFee => CommentExtraActionEnum.RefundFee,
        CommentExtraAction.TransferTo => CommentExtraActionEnum.TransferReceived,
        CommentExtraAction.TransferFrom => CommentExtraActionEnum.TransferSent,
        CommentExtraAction.InvitationAcceptedByPlayer => CommentExtraActionEnum.InvitationAcceptedByPlayer,
        CommentExtraAction.RestoredFromNotifications => CommentExtraActionEnum.RestoredFromNotifications,
        CommentExtraAction.RestoredFromExport => CommentExtraActionEnum.RestoredFromExport,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };

    internal static FinanceOperationTypeEnum ToApiOperationType(FinanceOperationType type) => type switch
    {
        FinanceOperationType.PreferentialFeeRequest => FinanceOperationTypeEnum.PreferentialFeeRequest,
        FinanceOperationType.Submit => FinanceOperationTypeEnum.Submit,
        FinanceOperationType.Online => FinanceOperationTypeEnum.Online,
        FinanceOperationType.Refund => FinanceOperationTypeEnum.Refund,
        FinanceOperationType.TransferTo => FinanceOperationTypeEnum.TransferSent,
        FinanceOperationType.TransferFrom => FinanceOperationTypeEnum.TransferReceived,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    internal static FinanceOperationStateEnum ToApiOperationState(FinanceOperationState state) => state switch
    {
        FinanceOperationState.Approved => FinanceOperationStateEnum.Approved,
        FinanceOperationState.Proposed => FinanceOperationStateEnum.Proposed,
        FinanceOperationState.Declined => FinanceOperationStateEnum.Declined,
        FinanceOperationState.Invalid => FinanceOperationStateEnum.Invalid,
        FinanceOperationState.Expired => FinanceOperationStateEnum.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };
}
