using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.Comments;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.Services.Interfaces;
using JoinRpg.WebPortal.Managers.Comments;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Test.Comments;

/// <summary>
/// <see cref="CommentApiViewService"/> — общий слой комментариев для x-game-api и MCP (ADR012).
/// </summary>
/// <remarks>
/// Что чтение не сдвигает отметку прочтения, проверяет и интеграционный <c>XApiCommentsTests</c>; здесь на
/// такую попытку упадёт фейк <see cref="ICommentDiscussionService"/>.
/// </remarks>
public class CommentApiViewServiceTest
{
    private static readonly CommentDiscussionId DiscussionId = new(700);
    private static readonly DateTime Start = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly MockedProject mock = new();
    private readonly FakeCommentDiscussionRepository discussions = new();
    private readonly FakeUserRepository users;
    private readonly RecordingCommentService commentService = new();

    public CommentApiViewServiceTest() => users = new FakeUserRepository(mock);

    private ProjectIdentification ProjectId => mock.ProjectInfo.ProjectId;
    private UserIdentification Master => new(mock.Master.UserId);
    private UserIdentification Player => new(mock.Player.UserId);

    private CommentApiViewService CreateService(UserIdentification? currentUser = null)
        => new(
            discussions,
            users,
            new FakeProjectMetadataRepository(mock),
            new FakeCurrentUserAccessor(currentUser ?? Master),
            commentService);

    private CommentInfo Comment(int id, DateTime? createdAt = null)
        => new(
            new CommentId(id),
            ParentCommentId: null,
            Master,
            createdAt ?? Start.AddMinutes(id),
            IsCommentByPlayer: false,
            IsVisibleToPlayer: true,
            ExtraAction: null,
            new MarkdownString($"текст {id}"),
            Finance: null);

    private ClaimIdentification AddClaimDiscussion(params CommentInfo[] comments)
    {
        var claimId = mock.CreateClaim(mock.Character, mock.Player).GetId();
        _ = discussions.Add(new CommentDiscussionInfo(DiscussionId, new ClaimDiscussionOwner(claimId), comments));
        return claimId;
    }

    private async Task<DiscussionComments> Get(int limit = ICommentApiViewService.MaxComments, int? before = null)
        => (await CreateService().GetCommentsOrDefault(ProjectId, DiscussionId, limit, CommentId.FromOptional(before))).ShouldNotBeNull();

    private static int[] Ids(DiscussionComments result) => [.. result.Comments.Select(comment => comment.CommentId)];

    /// <summary>Игрок — автор заявки, и на сайте её обсуждение видит; этот слой — только для мастеров.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NonMaster_IsRefused(bool isClaimPlayer)
    {
        _ = AddClaimDiscussion(Comment(1));
        var service = CreateService(isClaimPlayer ? Player : new UserIdentification(999));

        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetCommentsOrDefault(ProjectId, DiscussionId));
        // Отказ не зависит от того, есть ли обсуждение.
        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => service.GetCommentsOrDefault(ProjectId, new CommentDiscussionId(1)));
    }

    [Fact]
    public async Task MissingAndForeignDiscussions_AreTheSame()
    {
        var foreignProject = new ProjectIdentification(ProjectId.Value + 1);
        var foreignClaim = new CommentDiscussionId(701);
        var foreignThread = new CommentDiscussionId(702);
        _ = discussions.Add(new CommentDiscussionInfo(
            foreignClaim, new ClaimDiscussionOwner(new ClaimIdentification(foreignProject, 1)), [Comment(1)]));
        _ = discussions.Add(new CommentDiscussionInfo(
            foreignThread,
            new ForumDiscussionOwner(
                new ForumThreadIdentification(foreignProject, 1),
                new CharacterGroupIdentification(foreignProject, 1),
                IsVisibleToPlayer: true),
            [Comment(2)]));

        foreach (var id in new[] { new CommentDiscussionId(1), foreignClaim, foreignThread })
        {
            (await CreateService().GetCommentsOrDefault(ProjectId, id)).ShouldBeNull();
            // С границей — тоже: иначе ошибка про комментарий выдала бы, что обсуждение существует.
            (await CreateService().GetCommentsOrDefault(ProjectId, id, beforeCommentId: new CommentId(777))).ShouldBeNull();
        }
    }

    [Theory]
    [InlineData(CommentApiSource.Mcp, true, null, "*Написано с помощью ИИ*")]
    [InlineData(CommentApiSource.XGameApi, false, 5, "*Отправлено через API*")]
    public async Task AddComment_AppendsMark_AndPassesTheRest(
        CommentApiSource source, bool isVisibleToPlayer, int? parentCommentId, string mark)
    {
        var claimId = AddClaimDiscussion(Comment(5));
        var parent = CommentId.FromOptional(parentCommentId);

        var result = (await CreateService().AddCommentOrDefault(
            ProjectId, DiscussionId, "**Привет**", isVisibleToPlayer, parent, source)).ShouldNotBeNull();

        var expectedText = $"**Привет**\n\n{mark}";
        commentService.Added.ShouldHaveSingleItem().ShouldBe((DiscussionId, parent, isVisibleToPlayer, expectedText));
        result.Text.ShouldBe(expectedText);
        result.DiscussionId.ShouldBe(DiscussionId.Value);
        result.ClaimId.ShouldBe(claimId.ClaimId);
        result.ForumThreadId.ShouldBeNull();
    }

    /// <summary>
    /// Доменный сервис игрока на его заявке пустил бы, поэтому отказ обязан прийти отсюда. И он важнее
    /// остальных отказов: посторонний не должен узнать даже, есть ли обсуждение.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddComment_NonMaster_IsRefusedFirst(bool isClaimPlayer)
    {
        _ = AddClaimDiscussion(Comment(1));
        var service = CreateService(isClaimPlayer ? Player : new UserIdentification(999));

        foreach (var (discussionId, text) in new[] { (DiscussionId, "Текст"), (DiscussionId, ""), (new CommentDiscussionId(1), "Текст") })
        {
            _ = await Should.ThrowAsync<NoAccessToProjectException>(
                () => service.AddCommentOrDefault(ProjectId, discussionId, text, true, null, CommentApiSource.XGameApi));
        }
        commentService.Added.ShouldBeEmpty();
    }

    /// <summary>Чужое обсуждение неотличимо от несуществующего — и с пустым текстом тоже.</summary>
    [Theory]
    [InlineData("Текст")]
    [InlineData("")]
    public async Task AddComment_MissingAndForeignDiscussions_AreTheSame(string text)
    {
        var foreign = new CommentDiscussionId(701);
        _ = discussions.Add(new CommentDiscussionInfo(
            foreign, new ClaimDiscussionOwner(new ClaimIdentification(new ProjectIdentification(ProjectId.Value + 1), 1)), []));

        foreach (var id in new[] { new CommentDiscussionId(1), foreign })
        {
            (await CreateService().AddCommentOrDefault(ProjectId, id, text, true, null, CommentApiSource.Mcp)).ShouldBeNull();
        }
        commentService.Added.ShouldBeEmpty();
    }

    /// <summary>С дописанной пометкой пустой текст пустым уже не был бы, и комментарий бы ушёл.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public async Task AddComment_EmptyText_IsRefused(string? text)
    {
        _ = AddClaimDiscussion();

        _ = await Should.ThrowAsync<FieldRequiredException>(
            () => CreateService().AddCommentOrDefault(ProjectId, DiscussionId, text!, true, null, CommentApiSource.Mcp));
        commentService.Added.ShouldBeEmpty();
    }

    [Fact]
    public async Task ClaimDiscussion_FillsComment()
    {
        var claimId = AddClaimDiscussion(
            Comment(1) with { Author = Player, IsCommentByPlayer = true, ExtraAction = CommentExtraAction.NewClaim, Text = null },
            Comment(2) with
            {
                ParentCommentId = new CommentId(1),
                IsVisibleToPlayer = false,
                Text = new MarkdownString("**Скрытое**"),
                ExtraAction = CommentExtraAction.PaidFee,
                Finance = new CommentFinanceInfo(
                    500, FinanceOperationType.Submit, FinanceOperationState.Proposed, new DateTime(2026, 9, 30, 23, 0, 0), PaymentType: null),
            });

        var result = await Get();

        result.DiscussionId.ShouldBe(DiscussionId.Value);
        result.ClaimId.ShouldBe(claimId.ClaimId);
        result.ForumThreadId.ShouldBeNull();
        result.TotalCount.ShouldBe(2);
        result.HasOlderComments.ShouldBeFalse();
        result.Comments.Length.ShouldBe(2);

        var first = result.Comments[0];
        first.CommentId.ShouldBe(1);
        first.ParentCommentId.ShouldBeNull();
        first.AuthorUserId.ShouldBe(Player.Value);
        first.AuthorDisplayName.ShouldBe("Player");
        first.IsCommentByPlayer.ShouldBeTrue();
        first.IsVisibleToPlayer.ShouldBeTrue();
        first.CreatedAt.ShouldBe(Start.AddMinutes(1));
        first.Text.ShouldBeNull();
        first.ExtraAction.ShouldBe(CommentExtraActionEnum.NewClaim);
        first.Finance.ShouldBeNull();

        var second = result.Comments[1];
        second.ParentCommentId.ShouldBe(1);
        second.AuthorUserId.ShouldBe(Master.Value);
        second.IsCommentByPlayer.ShouldBeFalse();
        second.IsVisibleToPlayer.ShouldBeFalse();
        // Исходный markdown, а не HTML.
        second.Text.ShouldBe("**Скрытое**");
        var finance = second.Finance.ShouldNotBeNull();
        finance.MoneyAmount.ShouldBe(500);
        finance.OperationType.ShouldBe(FinanceOperationTypeEnum.Submit);
        finance.State.ShouldBe(FinanceOperationStateEnum.Proposed);
        finance.OperationDate.ShouldBe(new DateOnly(2026, 9, 30));
        finance.LinkedClaimId.ShouldBeNull();

        // Имена двух авторов — одним запросом.
        users.CallCount.ShouldBe(1);
    }

    /// <summary>
    /// Мастеру тема отдаётся и тогда, когда игрокам она не видна, но все её комментарии тогда помечены
    /// скрытыми, какой бы флаг ни был у них самих.
    /// </summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public async Task ForumDiscussion_OwnerIsThread(bool threadIsVisible, bool commentIsVisible, bool expected)
    {
        _ = discussions.Add(new CommentDiscussionInfo(
            DiscussionId,
            new ForumDiscussionOwner(
                new ForumThreadIdentification(ProjectId, 50),
                new CharacterGroupIdentification(ProjectId, mock.Group.CharacterGroupId),
                threadIsVisible),
            [Comment(1) with { IsVisibleToPlayer = commentIsVisible }]));

        var result = await Get();

        result.ForumThreadId.ShouldBe(50);
        result.ClaimId.ShouldBeNull();
        var comment = result.Comments.ShouldHaveSingleItem();
        comment.CommentId.ShouldBe(1);
        comment.IsVisibleToPlayer.ShouldBe(expected);
    }

    [Theory]
    [InlineData(FinanceOperationType.TransferTo, -300, FinanceOperationTypeEnum.TransferSent)]
    [InlineData(FinanceOperationType.TransferFrom, 300, FinanceOperationTypeEnum.TransferReceived)]
    public async Task Transfer_HasLinkedClaim(FinanceOperationType type, int amount, FinanceOperationTypeEnum expectedType)
    {
        _ = AddClaimDiscussion(Comment(1) with
        {
            Finance = new CommentFinanceInfo(
                amount, type, FinanceOperationState.Approved, Start, PaymentType: null, new ClaimIdentification(ProjectId, 555)),
        });

        var finance = (await Get()).Comments.ShouldHaveSingleItem().Finance.ShouldNotBeNull();

        finance.OperationType.ShouldBe(expectedType);
        finance.MoneyAmount.ShouldBe(amount);
        finance.LinkedClaimId.ShouldBe(555);
    }

    [Fact]
    public async Task EmptyDiscussion_ReturnsNoComments()
    {
        _ = AddClaimDiscussion();

        var result = await Get();

        result.TotalCount.ShouldBe(0);
        result.HasOlderComments.ShouldBeFalse();
        result.Comments.ShouldBeEmpty();
    }

    [Fact]
    public async Task Default_ReturnsLast50_OldestFirst()
    {
        _ = AddClaimDiscussion([.. Enumerable.Range(1, 60).Reverse().Select(id => Comment(id))]);

        var result = await Get();

        Ids(result).ShouldBe(Enumerable.Range(11, 50));
        result.TotalCount.ShouldBe(60);
        result.HasOlderComments.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(ICommentApiViewService.MaxComments + 1)]
    public async Task LimitOutOfRange_Throws(int limit)
        => await Should.ThrowAsync<ArgumentOutOfRangeException>(() => CreateService().GetCommentsOrDefault(ProjectId, DiscussionId, limit));

    /// <summary>
    /// Листание по beforeCommentId проходит всё обсуждение без пропусков и повторов, хотя id идут не по
    /// времени: комментарий 100 восстановлен после аварии, а у 3 и 4 одно и то же время.
    /// </summary>
    [Fact]
    public async Task Paging_WalksWholeDiscussion_ByFeedOrder()
    {
        _ = AddClaimDiscussion(
            Comment(1), Comment(100, Start.AddMinutes(2)), Comment(4, Start.AddMinutes(3)), Comment(3), Comment(5));

        var last = await Get(limit: 2);
        Ids(last).ShouldBe([4, 5]);
        last.HasOlderComments.ShouldBeTrue();

        var middle = await Get(limit: 2, before: 4);
        Ids(middle).ShouldBe([100, 3]);
        middle.HasOlderComments.ShouldBeTrue();
        middle.TotalCount.ShouldBe(5);

        var first = await Get(limit: 2, before: 100);
        Ids(first).ShouldBe([1]);
        first.HasOlderComments.ShouldBeFalse();

        Ids(await Get(limit: 2, before: 1)).ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownBeforeComment_Throws()
    {
        _ = AddClaimDiscussion(Comment(1));

        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => Get(before: 777));
    }

    /// <summary>Каждое доменное значение отображается, и разные значения не склеиваются.</summary>
    [Fact]
    public void Enums_AreMappedOneToOne()
    {
        Enum.GetValues<CommentExtraAction>().Select(CommentApiViewService.ToApiExtraAction)
            .ShouldBe(Enum.GetValues<CommentExtraActionEnum>(), ignoreOrder: true);
        Enum.GetValues<FinanceOperationType>().Select(CommentApiViewService.ToApiOperationType)
            .ShouldBe(Enum.GetValues<FinanceOperationTypeEnum>(), ignoreOrder: true);
        Enum.GetValues<FinanceOperationState>().Select(CommentApiViewService.ToApiOperationState)
            .ShouldBe(Enum.GetValues<FinanceOperationStateEnum>(), ignoreOrder: true);
    }

    /// <summary>
    /// У перевода действие и операция в домене названы противоположно (см.
    /// <c>FinanceOperationsImpl.TransferPaymentAsync</c>), а в контракте — одинаково, по направлению денег.
    /// </summary>
    [Fact]
    public void Transfer_IsNamedByMoneyDirection()
    {
        CommentApiViewService.ToApiExtraAction(CommentExtraAction.TransferFrom).ShouldBe(CommentExtraActionEnum.TransferSent);
        CommentApiViewService.ToApiOperationType(FinanceOperationType.TransferTo).ShouldBe(FinanceOperationTypeEnum.TransferSent);

        CommentApiViewService.ToApiExtraAction(CommentExtraAction.TransferTo).ShouldBe(CommentExtraActionEnum.TransferReceived);
        CommentApiViewService.ToApiOperationType(FinanceOperationType.TransferFrom).ShouldBe(FinanceOperationTypeEnum.TransferReceived);
    }

    private sealed class RecordingCommentService : ICommentDiscussionService
    {
        public List<(CommentDiscussionId DiscussionId, CommentId? ParentCommentId, bool IsVisibleToPlayer, string Text)> Added { get; } = [];

        public Task AddComment(CommentDiscussionId discussionId, CommentId? parentCommentId, bool isVisibleToPlayer, string commentText)
        {
            Added.Add((discussionId, parentCommentId, isVisibleToPlayer, commentText));
            return Task.CompletedTask;
        }

        public Task ConcealComment(CommentId commentId) => throw new NotSupportedException();

        public Task UpdateReadCommentWatermark(CommentDiscussionId discussionId, CommentId maxCommentId)
            => throw new NotSupportedException();
    }
}
