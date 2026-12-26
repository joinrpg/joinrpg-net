using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.WebPortal.Managers.Comments;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

public class CommentMcpToolsTests
{
    private readonly FakeCommentApiViewService service = new();

    private CommentMcpTools Tools => new(service, McpPersonalDataTests.CreateAuthContext("1"));

    [Fact]
    public async Task PassesParameters()
    {
        (await Tools.GetComments(1, FakeCommentApiViewService.KnownDiscussionId)).ShouldBeSameAs(FakeCommentApiViewService.Discussion);
        service.LastCall.ShouldBe((new ProjectIdentification(1), 50, null));

        _ = await Tools.GetComments(1, FakeCommentApiViewService.KnownDiscussionId, limit: 10, beforeCommentId: 5);
        service.LastCall.ShouldBe((new ProjectIdentification(1), 10, new CommentId(5)));
    }

    /// <summary>В MCP enum'ы уходят строками: число модели ничего не говорит.</summary>
    [Fact]
    public async Task EnumsAreStrings_AndOperationDateHasNoTime()
    {
        var result = await Tools.GetComments(1, FakeCommentApiViewService.KnownDiscussionId);

        var comment = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions).GetProperty("comments")[0];
        comment.GetProperty("extraAction").GetString().ShouldBe("PaidFee");
        var finance = comment.GetProperty("finance");
        finance.GetProperty("operationType").GetString().ShouldBe("Online");
        finance.GetProperty("state").GetString().ShouldBe("Approved");
        finance.GetProperty("operationDate").GetString().ShouldBe("2026-10-01");
    }

    [Fact]
    public async Task UnknownDiscussion_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetComments(1, 404))).Message.ShouldContain("нет обсуждения 404");

    [Fact]
    public async Task UnknownBeforeComment_ThrowsClearError()
        => (await Should.ThrowAsync<McpException>(() => Tools.GetComments(
                1, FakeCommentApiViewService.KnownDiscussionId, beforeCommentId: FakeCommentApiViewService.UnknownCommentId)))
            .Message.ShouldContain($"нет комментария {FakeCommentApiViewService.UnknownCommentId}");

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task LimitOutOfRange_ThrowsClearError(int limit)
        => (await Should.ThrowAsync<McpException>(
                () => Tools.GetComments(1, FakeCommentApiViewService.KnownDiscussionId, limit)))
            .Message.ShouldContain("от 1 до 50");

    /// <summary>Согласие проверяется раньше всего остального, в том числе раньше параметров.</summary>
    [Fact]
    public async Task ProjectNotGranted_Throws()
    {
        (await Should.ThrowAsync<McpException>(
            () => Tools.GetComments(2, FakeCommentApiViewService.KnownDiscussionId, limit: 0))).Message.ShouldContain("не предоставлен");
        service.LastCall.ShouldBeNull();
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
                        LinkedClaimId = null,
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
    }
}
