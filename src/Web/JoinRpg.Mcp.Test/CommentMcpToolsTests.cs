using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Comments;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.WebPortal.Managers.Comments;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class CommentMcpToolsTests
{
    private static readonly ProjectDiscussionIdentification KnownDiscussion = new(1, FakeCommentApiViewService.KnownDiscussionId);

    private readonly FakeCommentApiViewService service = new();

    private CommentMcpTools Tools => CreateTools();

    private CommentMcpTools CreateTools(string scopes = "joinrpg.read")
        => new(service, LinkMcpToolsTests.Locator, McpPersonalDataTests.CreateAuthContext("1", scopes));

    [Fact]
    public async Task PassesParameters()
    {
        _ = await Tools.GetComments(KnownDiscussion);
        service.LastCall.ShouldBe((new ProjectIdentification(1), 50, null));

        _ = await Tools.GetComments(KnownDiscussion, limit: 10, beforeCommentId: new(1, 5));
        service.LastCall.ShouldBe((new ProjectIdentification(1), 10, new CommentId(5)));
    }

    [Fact]
    public async Task GetComments_IdsAreTyped()
    {
        var result = await Tools.GetComments(KnownDiscussion);

        result.DiscussionId.ShouldBe(KnownDiscussion);
        result.ClaimId.ShouldBe(new ClaimIdentification(1, 10));
        result.ForumThreadId.ShouldBeNull();
        result.TotalCount.ShouldBe(1);
        var comment = result.Comments.ShouldHaveSingleItem();
        comment.CommentId.ShouldBe(new ProjectCommentIdentification(1, 1));
        comment.ParentCommentId.ShouldBeNull();
        comment.AuthorUserId.ShouldBe(new UserIdentification(30));
        comment.Text.ShouldBe("Оплатил");
        comment.Finance.ShouldNotBeNull().LinkedClaimId.ShouldBe(new ClaimIdentification(1, 11));
    }

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task EnumsAreStrings_AndOperationDateHasNoTime()
    {
        var result = await Tools.GetComments(KnownDiscussion);

        var comment = JsonSerializer.SerializeToElement(result, McpToolRegistration.SerializerOptions).GetProperty("comments")[0];
        comment.GetProperty("extraAction").GetString().ShouldBe("PaidFee");
        var finance = comment.GetProperty("finance");
        finance.GetProperty("operationType").GetString().ShouldBe("Online");
        finance.GetProperty("state").GetString().ShouldBe("Approved");
        finance.GetProperty("operationDate").GetString().ShouldBe("2026-10-01");
    }

    [Fact]
    public async Task UnknownDiscussion_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetComments(new(1, 404))))
            .Message.ShouldContain("Обсуждения ProjectDiscussionId(1-404) нет");

    [Fact]
    public async Task UnknownBeforeComment_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetComments(
                KnownDiscussion, beforeCommentId: new(1, FakeCommentApiViewService.UnknownCommentId))))
            .Message.ShouldContain($"нет комментария ProjectCommentId(1-{FakeCommentApiViewService.UnknownCommentId})");

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task LimitOutOfRange_ThrowsClearError(int limit)
        => (await Should.ThrowAsync<McpException>(() => Tools.GetComments(KnownDiscussion, limit)))
            .Message.ShouldContain("от 1 до 50");

    /// <summary>Согласие проверяется раньше всего остального, в том числе раньше параметров.</summary>
    [Fact]
    public async Task ProjectNotGranted_Throws()
    {
        (await Should.ThrowAsync<McpException>(
            () => Tools.GetComments(new(2, FakeCommentApiViewService.KnownDiscussionId), limit: 0))).Message.ShouldContain("не предоставлен");
        service.LastCall.ShouldBeNull();
    }

    private Task<McpAddedComment> Add(
        int discussionId = FakeCommentApiViewService.KnownDiscussionId,
        int? parentCommentId = null,
        string scopes = "joinrpg.read joinrpg.comments.write")
        => CreateTools(scopes).AddComment(
            new(1, discussionId),
            "Текст",
            isVisibleToPlayer: false,
            ProjectCommentIdentification.FromOptional(new ProjectIdentification(1), parentCommentId));

    [Fact]
    public async Task AddComment_PassesParameters()
    {
        var added = await Add(parentCommentId: 5);

        added.DiscussionId.ShouldBe(KnownDiscussion);
        added.ClaimId.ShouldBe(new ClaimIdentification(1, 10));
        added.ForumThreadId.ShouldBeNull();
        added.Text.ShouldBe("Текст");
        added.DiscussionUrl.ShouldBe("https://joinrpg.example/1/goto/discussion/700");

        service.LastAdd.ShouldBe((
            new ProjectIdentification(1),
            new CommentDiscussionId(FakeCommentApiViewService.KnownDiscussionId),
            "Текст",
            false,
            new CommentId(5),
            CommentApiSource.Mcp));
    }

    /// <summary>
    /// Запасной рубеж на случай, если проверка на уровне HTTP не сработала. Чтению то же согласие не мешает.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("joinrpg.read")]
    [InlineData("joinrpg.read joinrpg.characters.write")]
    public async Task AddComment_WithoutScope_Throws(string scopes)
    {
        (await Should.ThrowAsync<McpException>(() => Add(scopes: scopes))).Message.ShouldContain("joinrpg.comments.write");
        service.LastAdd.ShouldBeNull();

        _ = await CreateTools(scopes).GetComments(KnownDiscussion);
    }

    [Fact]
    public async Task AddComment_UnknownDiscussion_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(() => Add(discussionId: 404)))
            .Message.ShouldContain("Обсуждения ProjectDiscussionId(1-404) нет");

    public static TheoryData<Exception, string> Refusals => new()
    {
        { new FieldRequiredException("text"), "текст пустой" },
        { new ParentCommentNotFoundException(5), "нет комментария ProjectCommentId(1-5)" },
        { new VisibleReplyToHiddenCommentException(5), "isVisibleToPlayer = false" },
        // Заблокированный проект — частный случай неактивного, а объяснение у него своё.
        { new ProjectBlockedException(new ProjectIdentification(1)), "заблокирован" },
        { new ProjectDeactivatedException(new ProjectIdentification(1)), "в архиве" },
        { new NoAccessToProjectException(new MockedProject().ProjectInfo, userId: 1), "не мастер" },
    };

    /// <summary>Любое другое исключение SDK показал бы модели как «An error occurred», без причины.</summary>
    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task AddComment_DomainRefusal_ThrowsClearError(Exception refusal, string expected)
    {
        service.Refusal = refusal;

        (await Should.ThrowAsync<McpException>(() => Add(parentCommentId: 5))).Message.ShouldContain(expected);
    }

    private sealed class FakeCommentApiViewService : ICommentApiViewService
    {
        public const int KnownDiscussionId = 700;
        public const int UnknownCommentId = 777;

        public static readonly DiscussionComments Discussion = new()
        {
            DiscussionId = KnownDiscussionId,
            ClaimId = 10,
            ForumThreadId = null,
            TotalCount = 1,
            HasOlderComments = false,
            Comments =
            [
                new DiscussionComment
                {
                    CommentId = 1,
                    ParentCommentId = null,
                    AuthorUserId = 30,
                    AuthorDisplayName = "Nick",
                    IsCommentByPlayer = true,
                    IsVisibleToPlayer = true,
                    CreatedAt = new DateTime(2026, 10, 1),
                    Text = "Оплатил",
                    ExtraAction = CommentExtraActionEnum.PaidFee,
                    Finance = new CommentFinance
                    {
                        MoneyAmount = 500,
                        OperationType = FinanceOperationTypeEnum.Online,
                        State = FinanceOperationStateEnum.Approved,
                        OperationDate = new DateOnly(2026, 10, 1),
                        LinkedClaimId = 11,
                    },
                },
            ],
        };

        public (ProjectIdentification ProjectId, int Limit, CommentId? Before)? LastCall { get; private set; }

        public Task<DiscussionComments?> GetCommentsOrDefault(
            ProjectIdentification projectId, CommentDiscussionId discussionId, int limit, CommentId? beforeCommentId)
        {
            LastCall = (projectId, limit, beforeCommentId);
            return beforeCommentId?.Value == UnknownCommentId
                ? throw new JoinRpgEntityNotFoundException(UnknownCommentId, "Comment")
                : Task.FromResult(discussionId.Value == KnownDiscussionId ? Discussion : null);
        }

        public static readonly AddedComment Added = new()
        {
            DiscussionId = KnownDiscussionId,
            ClaimId = 10,
            ForumThreadId = null,
            Text = "Текст",
        };

        public Exception? Refusal { get; set; }

        public (ProjectIdentification ProjectId, CommentDiscussionId DiscussionId, string Text, bool IsVisibleToPlayer,
            CommentId? Parent, CommentApiSource Source)? LastAdd
        { get; private set; }

        public Task<AddedComment?> AddCommentOrDefault(
            ProjectIdentification projectId, CommentDiscussionId discussionId, string text, bool isVisibleToPlayer,
            CommentId? parentCommentId, CommentApiSource source)
        {
            LastAdd = (projectId, discussionId, text, isVisibleToPlayer, parentCommentId, source);
            return Refusal is not null
                ? Task.FromException<AddedComment?>(Refusal)
                : Task.FromResult(discussionId.Value == KnownDiscussionId ? Added : null);
        }
    }
}
