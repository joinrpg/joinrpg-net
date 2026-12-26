using System.Net;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Comments;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Projects;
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
        var (threadId, discussionId) = await CreateThread(projectId, hideFromUser);
        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, sp =>
            sp.AddThreadComment(threadId, parentCommentId: null, isVisibleToPlayer: true, "Второй в теме"));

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

    [Fact]
    public async Task AddComment_ToClaim_MarksText_KeepsVisibilityAndParent()
    {
        var claim = await CreateClaim();

        var added = await fixture.MasterClient.AddCommentAsync(
            claim.ProjectId, claim.DiscussionId, new AddCommentRequest { Text = "Скрытый", IsVisibleToPlayer = false });

        added.ClaimId.ShouldBe(claim.ClaimId.ClaimId);
        added.ForumThreadId.ShouldBeNull();
        added.Text.ShouldBe("Скрытый\n\n*Отправлено через API*");
        var hidden = (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId)).Comments[^1];
        hidden.Text.ShouldBe(added.Text);
        hidden.IsVisibleToPlayer.ShouldBeFalse();
        hidden.IsCommentByPlayer.ShouldBeFalse();
        hidden.AuthorUserId.ShouldBe(fixture.MasterUserId.Value);
        hidden.ParentCommentId.ShouldBeNull();
        (await GetStatus()).ShouldBe(ClaimStatusEnum.AddedByUser);

        _ = await fixture.MasterClient.AddCommentAsync(
            claim.ProjectId,
            claim.DiscussionId,
            new AddCommentRequest { Text = "Ответ", IsVisibleToPlayer = false, ParentCommentId = hidden.CommentId });
        (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId)).Comments[^1]
            .ParentCommentId.ShouldBe(hidden.CommentId);

        // Видимый игроку комментарий переводит заявку в «обсуждается» — так обещает описание метода.
        _ = await fixture.MasterClient.AddCommentAsync(
            claim.ProjectId, claim.DiscussionId, new AddCommentRequest { Text = "Видимый", IsVisibleToPlayer = true });
        (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId)).Comments[^1]
            .IsVisibleToPlayer.ShouldBeTrue();
        (await GetStatus()).ShouldBe(ClaimStatusEnum.Discussed);

        async Task<ClaimStatusEnum> GetStatus()
            => (await fixture.MasterClient.GetClaimAsync(claim.ProjectId, claim.ClaimId.ClaimId)).Status;
    }

    [Fact]
    public async Task AddComment_ToForumThread()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var (threadId, discussionId) = await CreateThread(projectId, hideFromUser: false);

        var added = await fixture.MasterClient.AddCommentAsync(
            projectId, discussionId, new AddCommentRequest { Text = "Второй в теме", IsVisibleToPlayer = true });

        added.ForumThreadId.ShouldBe(threadId.ThreadId);
        added.ClaimId.ShouldBeNull();
        (await fixture.MasterClient.GetCommentsAsync(projectId, discussionId)).Comments[^1].Text.ShouldBe(added.Text);
    }

    /// <summary>
    /// В собственной заявке мастера скрытый комментарий остаётся скрытым, а видимый — ответ игрока: приглашение
    /// переходит в «обсуждается». Так обещают описание метода и ADR012 §6.
    /// </summary>
    [Fact]
    public async Task AddComment_ToOwnClaimOfMaster_RespectsVisibility()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var character = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());
        var claimId = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<IClaimService>().AddClaimFromMaster(
                new CharacterIdentification(projectId, character.CharacterId),
                fixture.MasterUserId,
                "Приглашаю себя",
                FieldLayerContainer.Empty(projectInfo));
        });
        var claim = await fixture.MasterClient.GetClaimAsync(projectId, claimId.ClaimId);
        claim.Status.ShouldBe(ClaimStatusEnum.AddedByMaster);

        _ = await fixture.MasterClient.AddCommentAsync(
            projectId, claim.CommentDiscussionId, new AddCommentRequest { Text = "Себе", IsVisibleToPlayer = false });

        var hidden = await GetLastComment();
        hidden.Text.ShouldStartWith("Себе");
        hidden.IsVisibleToPlayer.ShouldBeFalse();
        (await GetStatus()).ShouldBe(ClaimStatusEnum.AddedByMaster);

        _ = await fixture.MasterClient.AddCommentAsync(
            projectId,
            claim.CommentDiscussionId,
            new AddCommentRequest { Text = "Ответ", IsVisibleToPlayer = false, ParentCommentId = hidden.CommentId });
        var reply = await GetLastComment();
        reply.ParentCommentId.ShouldBe(hidden.CommentId);
        reply.IsVisibleToPlayer.ShouldBeFalse();

        _ = await fixture.MasterClient.AddCommentAsync(
            projectId, claim.CommentDiscussionId, new AddCommentRequest { Text = "Согласен", IsVisibleToPlayer = true });
        (await GetLastComment()).IsVisibleToPlayer.ShouldBeTrue();
        (await GetStatus()).ShouldBe(ClaimStatusEnum.Discussed);

        async Task<DiscussionComment> GetLastComment()
            => (await fixture.MasterClient.GetCommentsAsync(projectId, claim.CommentDiscussionId)).Comments[^1];

        async Task<ClaimStatusEnum> GetStatus()
            => (await fixture.MasterClient.GetClaimAsync(projectId, claimId.ClaimId)).Status;
    }

    /// <summary>В архивном проекте заявку комментировать можно (ADR014), а тему форума — нет.</summary>
    [Fact]
    public async Task AddComment_InArchivedProject_OnlyToClaim()
    {
        var claim = await CreateClaim();
        var (_, threadDiscussionId) = await CreateThread(claim.ProjectId, hideFromUser: false);
        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, sp =>
            sp.GetRequiredService<IProjectService>().CloseProject(claim.ProjectId, publishPlot: false));
        var request = new AddCommentRequest { Text = "После игры", IsVisibleToPlayer = true };

        (await fixture.MasterClient.AddCommentMessageAsync(claim.ProjectId, threadDiscussionId, request))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, threadDiscussionId)).TotalCount.ShouldBe(1);

        var added = await fixture.MasterClient.AddCommentAsync(claim.ProjectId, claim.DiscussionId, request);
        (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId)).Comments[^1].Text.ShouldBe(added.Text);
    }

    [Fact]
    public async Task AddComment_Errors()
    {
        const string password = "Password123!";
        var (playerId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(fixture.Factory.Services, password: password);
        var claim = await CreateClaim(playerId, email);
        var otherProjectId = await fixture.CreateNewProject(fixture.MasterUserId);
        _ = await fixture.MasterClient.AddCommentAsync(
            claim.ProjectId, claim.DiscussionId, new AddCommentRequest { Text = "Скрытый", IsVisibleToPlayer = false });
        var before = (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId)).Comments;
        var valid = new { text = "Текст", isVisibleToPlayer = true };

        // Видимость нельзя забыть: без неё комментарий для мастеров мог бы уйти игроку или наоборот.
        (await Status(fixture.MasterClient, new { text = "Текст" })).ShouldBe(HttpStatusCode.BadRequest);
        (await Status(fixture.MasterClient, new { text = "Текст", isVisibleToPlayer = (bool?)null })).ShouldBe(HttpStatusCode.BadRequest);
        (await Status(fixture.MasterClient, new { isVisibleToPlayer = true })).ShouldBe(HttpStatusCode.BadRequest);
        (await Status(fixture.MasterClient, new { text = " \n ", isVisibleToPlayer = true })).ShouldBe(HttpStatusCode.BadRequest);

        (await Status(fixture.AnonymousXApiClient, valid)).ShouldBe(HttpStatusCode.Unauthorized);
        // Игрок этой самой заявки: на сайте он в ней комментирует, через x-game-api — нет.
        var player = await XApiClient.CreateXApiClient(fixture.Factory.CreateClient(), email, password);
        (await Status(player, valid)).ShouldBe(HttpStatusCode.Forbidden);

        // Мастер обоих проектов, но обсуждение — из другого.
        (await Status(fixture.MasterClient, valid, otherProjectId)).ShouldBe(HttpStatusCode.NotFound);
        (await Status(fixture.MasterClient, valid, discussionId: int.MaxValue)).ShouldBe(HttpStatusCode.NotFound);
        (await Status(fixture.MasterClient, new { text = "Текст", isVisibleToPlayer = true, parentCommentId = int.MaxValue }))
            .ShouldBe(HttpStatusCode.NotFound);

        // Видимый ответ на скрытый комментарий.
        (await Status(fixture.MasterClient, new { text = "Текст", isVisibleToPlayer = true, parentCommentId = before[^1].CommentId }))
            .ShouldBe(HttpStatusCode.Conflict);

        await TestUserProjectHelpers.BlockProjectAsync(fixture.Factory.Services, claim.ProjectId);
        (await Status(fixture.MasterClient, valid)).ShouldBe(HttpStatusCode.Conflict);

        // Ни один отказ комментария не оставил.
        (await fixture.MasterClient.GetCommentsAsync(claim.ProjectId, claim.DiscussionId)).TotalCount.ShouldBe(before.Length);

        async Task<HttpStatusCode> Status(XApiClient client, object body, ProjectIdentification? projectId = null, int? discussionId = null)
            => (await client.AddCommentMessageAsync(projectId ?? claim.ProjectId, discussionId ?? claim.DiscussionId, body)).StatusCode;
    }

    private async Task<(ForumThreadIdentification ThreadId, int DiscussionId)> CreateThread(ProjectIdentification projectId, bool hideFromUser)
    {
        var threadId = await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<IForumService>().CreateThread(
                projectInfo.GroupTree.RootGroupId, "Тема", "Первый в теме", hideFromUser, emailEverybody: false);
        });

        using var scope = fixture.Factory.Services.CreateScope();
        // Через x-game-api id обсуждения темы пока не узнать (#6755).
        var discussionId = scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<ForumThread>()
            .Where(thread => thread.ForumThreadId == threadId.ThreadId)
            .Select(thread => thread.CommentDiscussionId)
            .Single();
        return (threadId, discussionId);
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
