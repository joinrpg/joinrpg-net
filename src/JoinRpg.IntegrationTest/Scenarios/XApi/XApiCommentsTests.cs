using System.Net;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Comments;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Комментарии обсуждений в x-game-api — на настоящей БД, для заявки и для темы форума.
/// </summary>
[Collection("XApi")]
public class XApiCommentsTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task ClaimDiscussion_ReadsHiddenAndFinance_AndDoesNotMarkAsRead()
    {
        var claim = await CreateClaim();
        await fixture.ApproveClaim(claim.ClaimId);
        await AddClaimComment(claim.ClaimId, isVisibleToPlayer: false, "**Скрытый** комментарий");
        var operationDate = DateTime.UtcNow.Date.AddDays(-1);
        await fixture.Factory.Services.RunAsAsync(claim.PlayerId, sp =>
            sp.GetRequiredService<IFinanceService>().RequestPreferentialFee(new MarkMeAsPreferentialFeeOperationRequest
            {
                ProjectId = claim.ProjectId,
                ClaimId = claim.ClaimId.ClaimId,
                Contents = "Я студент",
                OperationDate = operationDate,
            }));

        var result = await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId);

        result.DiscussionId.ShouldBe(claim.DiscussionId);
        result.ClaimId.ShouldBe(claim.ClaimId.ClaimId);
        result.ForumThreadId.ShouldBeNull();
        result.HasOlderComments.ShouldBeFalse();
        result.TotalCount.ShouldBe(result.Comments.Length);
        result.Comments.Select(comment => comment.ExtraAction).ShouldBe(
            [
                CommentExtraActionEnum.NewClaim,
                CommentExtraActionEnum.ApproveByMaster,
                null,
                CommentExtraActionEnum.RequestPreferential,
            ]);

        var created = result.Comments[0];
        created.AuthorUserId.ShouldBe(claim.PlayerId.Value);
        // Ника у тестового игрока нет, поэтому отображаемое имя — часть email до «@».
        created.AuthorDisplayName.ShouldBe(claim.PlayerEmail.Split('@')[0]);
        created.IsCommentByPlayer.ShouldBeTrue();
        created.IsVisibleToPlayer.ShouldBeTrue();
        created.Text.ShouldBe("Заявка от игрока");

        var hidden = result.Comments[2];
        hidden.AuthorUserId.ShouldBe(fixture.MasterUserId.Value);
        hidden.IsCommentByPlayer.ShouldBeFalse();
        hidden.IsVisibleToPlayer.ShouldBeFalse();
        hidden.Text.ShouldBe("**Скрытый** комментарий");
        hidden.Finance.ShouldBeNull();

        var finance = result.Comments[3].Finance.ShouldNotBeNull();
        finance.OperationType.ShouldBe(FinanceOperationTypeEnum.PreferentialFeeRequest);
        finance.State.ShouldBe(FinanceOperationStateEnum.Proposed);
        finance.OperationDate.ShouldBe(DateOnly.FromDateTime(operationDate));

        // На сайте комментарии остаются для мастера новыми.
        using var scope = fixture.Factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<ICommentDiscussionRepository>()
            .GetReadWatermark(new CommentDiscussionId(claim.DiscussionId), fixture.MasterUserId)).ShouldBeNull();
    }

    /// <summary>В теме, скрытой от игроков, скрыты и комментарии, собственный флаг которых этого не показывает.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForumDiscussion_OwnerIsThread(bool hideFromUser)
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var threadId = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<IForumService>().CreateThread(
                projectInfo.GroupTree.RootGroupId, "Тема", "Первый в теме", hideFromUser, emailEverybody: false);
        });
        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, sp =>
            sp.AddThreadComment(threadId, parentCommentId: null, isVisibleToPlayer: true, "Второй в теме"));

        using var scope = fixture.Factory.Services.CreateScope();
        // Через x-game-api id обсуждения темы пока не узнать (#6755).
        var discussionId = scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<ForumThread>()
            .Where(thread => thread.ForumThreadId == threadId.ThreadId)
            .Select(thread => thread.CommentDiscussionId)
            .Single();

        var result = await fixture.MasterClient.GetCommentsAsync(projectId, discussionId);

        result.ForumThreadId.ShouldBe(threadId.ThreadId);
        result.ClaimId.ShouldBeNull();
        result.Comments.Select(comment => comment.Text).ShouldBe(["Первый в теме", "Второй в теме"]);
        result.Comments.ShouldAllBe(comment => comment.IsVisibleToPlayer == !hideFromUser);
        result.Comments.ShouldAllBe(comment => comment.ExtraAction == null && comment.Finance == null);
    }

    [Fact]
    public async Task Paging_AndEnumsAsNumbers()
    {
        var claim = await CreateClaim();
        await AddClaimComment(claim.ClaimId, isVisibleToPlayer: true, "Второй");
        await AddClaimComment(claim.ClaimId, isVisibleToPlayer: true, "Третий");

        var last = await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId, "limit=2");
        last.Comments.Select(comment => comment.Text).ShouldBe(["Второй", "Третий"]);
        last.TotalCount.ShouldBe(3);
        last.HasOlderComments.ShouldBeTrue();

        var response = await fixture.MasterClient.GetRawAsync(
            $"/x-game-api/{claim.ProjectId.Value}/discussions/{claim.DiscussionId}/comments?limit=2&beforeCommentId={last.Comments[0].CommentId}");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("hasOlderComments").GetBoolean().ShouldBeFalse();
        var comments = json.RootElement.GetProperty("comments");
        comments.GetArrayLength().ShouldBe(1);
        comments[0].GetProperty("extraAction").GetInt32().ShouldBe((int)CommentExtraActionEnum.NewClaim);
    }

    [Fact]
    public async Task Errors()
    {
        var claim = await CreateClaim();
        var otherProjectId = await fixture.CreateNewProject(fixture.MasterUserId);

        (await Status(fixture.MasterClient, claim.ProjectId, claim.DiscussionId)).ShouldBe(HttpStatusCode.OK);
        // Мастер обоих проектов, но обсуждение — из другого.
        (await Status(fixture.MasterClient, otherProjectId, claim.DiscussionId)).ShouldBe(HttpStatusCode.NotFound);
        (await Status(fixture.MasterClient, claim.ProjectId, int.MaxValue)).ShouldBe(HttpStatusCode.NotFound);
        (await Status(fixture.MasterClient, claim.ProjectId, claim.DiscussionId, "beforeCommentId=2147483647")).ShouldBe(HttpStatusCode.NotFound);
        (await Status(fixture.MasterClient, claim.ProjectId, claim.DiscussionId, "limit=0")).ShouldBe(HttpStatusCode.BadRequest);
        (await Status(fixture.MasterClient, claim.ProjectId, claim.DiscussionId, "limit=51")).ShouldBe(HttpStatusCode.BadRequest);
        (await Status(fixture.AnonymousXApiClient, claim.ProjectId, claim.DiscussionId)).ShouldBe(HttpStatusCode.Unauthorized);

        // Игрок этой самой заявки: на сайте обсуждение он видит, через x-game-api — нет.
        const string password = "Password123!";
        var (playerId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(fixture.Factory.Services, password: password);
        var ownClaim = await CreateClaim(playerId, email);
        var player = await XApiClient.CreateXApiClient(fixture.Factory.CreateClient(), email, password);
        (await Status(player, ownClaim.ProjectId, ownClaim.DiscussionId)).ShouldBe(HttpStatusCode.Forbidden);

        static async Task<HttpStatusCode> Status(XApiClient client, ProjectIdentification projectId, int discussionId, string query = "")
            => (await client.GetRawAsync($"/x-game-api/{projectId.Value}/discussions/{discussionId}/comments?{query}")).StatusCode;
    }

    private Task AddClaimComment(ClaimIdentification claimId, bool isVisibleToPlayer, string text)
        => fixture.Factory.Services.RunAsAsync(
            fixture.MasterUserId, sp => sp.AddClaimComment(claimId, parentCommentId: null, isVisibleToPlayer, text));

    private async Task<CreatedClaim> CreateClaim()
    {
        var (playerId, email) = await fixture.CreatePlayerWithEmail();
        return await CreateClaim(playerId, email);
    }

    private async Task<CreatedClaim> CreateClaim(UserIdentification playerId, string playerEmail)
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        await fixture.OpenClaims(projectId);
        var character = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());
        var claimId = await fixture.AddClaim(new CharacterIdentification(projectId, character.CharacterId), playerId);

        // Id обсуждения — оттуда же, откуда его возьмёт внешняя система.
        var details = await fixture.MasterClient.GetClaimAsync(projectId, claimId.ClaimId);
        return new CreatedClaim(projectId, claimId, details.CommentDiscussionId, playerId, playerEmail);
    }

    private sealed record CreatedClaim(
        ProjectIdentification ProjectId, ClaimIdentification ClaimId, int DiscussionId, UserIdentification PlayerId, string PlayerEmail);
}
