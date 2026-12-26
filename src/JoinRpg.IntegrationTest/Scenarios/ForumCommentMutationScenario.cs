using System.Net;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Forums;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.ProjectAccess;
using JoinRpg.Services.Interfaces.Projects;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// POST-ручки комментариев форума под мастером: добавить комментарий и скрыть его от игроков.
/// </summary>
/// <remarks>
/// Смоук по страницам (<see cref="AllGetPagesSmokeScenario"/>) ходит только по GET, а в прод-логах
/// <c>forums/createcomment</c> и <c>forums/ConcealComment</c> догружали <c>ProjectAcls</c>: права
/// проверялись через навигацию <c>discussion.Project.ProjectAcls</c>, а не по <c>ProjectInfo</c>
/// (#4989). Проверку ленивых загрузок делает <c>LazyLoadAssertingHandler</c> на клиенте фабрики:
/// число догрузок по обоим маршрутам сверяется с <c>lazy-loads-baseline.json</c>
/// (см. docs/lazy-loads-baseline.md).
/// </remarks>
public class ForumCommentMutationScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task ForumCommentMutations_WorkUnderMaster()
    {
        UserIdentification masterId;
        string email;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Проект для комментариев форума");
        }

        var threadId = await factory.Services.RunAsAsync(
            masterId,
            async sp =>
            {
                var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
                return await sp.GetRequiredService<IForumService>().CreateThread(
                    projectInfo.GroupTree.RootGroupId,
                    "Тема для комментариев",
                    "Первый комментарий в теме",
                    hideFromUser: false,
                    emailEverybody: false);
            });

        var discussionId = GetDiscussionId(threadId);

        // Редиректы намеренно не проходим: успех — 302 на тему, а переход по нему замерил бы
        // ленивые загрузки уже другого маршрута.
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(
            factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }),
            email,
            followsRedirects: false);

        var project = projectId.Value;
        var threadUrl = $"{project}/forums/{threadId.ThreadId}/ViewThread";

        var token = await client.GetAntiforgeryTokenAsync(threadUrl);
        var created = await client.PostFormAsync(
            $"{project}/forums/createcomment",
            token,
            ("ProjectId", project.ToString()),
            ("CommentDiscussionId", discussionId.ToString()),
            ("CommentText", "Комментарий через ручку"),
            ("HideFromUser", "false"));
        created.StatusCode.ShouldBe(HttpStatusCode.Found);

        // Ручка на ошибке тоже отвечает редиректом, поэтому успех проверяем по базе.
        var commentId = GetCommentId(discussionId, "Комментарий через ручку")
            ?? throw new ShouldAssertException("Комментарий не добавлен");

        token = await client.GetAntiforgeryTokenAsync(threadUrl);
        var concealed = await client.PostFormAsync(
            $"{project}/forums/concealcomment?commentId={commentId}",
            token);
        concealed.StatusCode.ShouldBe(HttpStatusCode.Found);

        IsVisibleToPlayer(commentId).ShouldBeFalse();
    }

    /// <summary>
    /// Та же ручка <c>forums/createcomment</c> обслуживает и обсуждение заявки — там комментарий уходит
    /// в операцию заявки (через <see cref="ICommentDiscussionService.AddComment"/>), и на проде этот путь догружал свой набор таблиц
    /// (<c>Claims</c>, <c>FinanceOperations</c>, #4986).
    /// </summary>
    /// <remarks>
    /// Отвечаем и игроку, и другому мастеру: игрока write-хэндл заявки грузит сам, а автора-мастера — нет,
    /// и ответ ему догружал <c>Users</c> лениво (#6792).
    /// </remarks>
    [Fact]
    public async Task CreateComment_InClaimDiscussion_WorksUnderMaster()
    {
        UserIdentification masterId;
        string email;
        ProjectIdentification projectId;
        UserIdentification playerId;
        UserIdentification otherMasterId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Проект для комментариев в заявке");
            playerId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
            otherMasterId = await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
        }

        var (threadId, characterId) = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            await sp.GetRequiredService<IProjectAccessService>().GrantAccess(new GrantAccessRequest
            {
                ProjectId = projectId,
                UserId = otherMasterId,
                Role = new("Второй мастер"),
                Permissions = [Permission.CanManageClaims],
            });

            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            await sp.GetRequiredService<IProjectService>().SetClaimSettings(
                projectId,
                projectInfo.ClaimSettings with { AutoAcceptClaims = false, IsAcceptingClaims = true });

            // Тема нужна только как страница с antiforgery-токеном.
            var threadId = await sp.GetRequiredService<IForumService>().CreateThread(
                projectInfo.GroupTree.RootGroupId,
                "Тема ради токена",
                "Первый комментарий в теме",
                hideFromUser: false,
                emailEverybody: false);

            var characterId = await sp.GetRequiredService<ICharacterService>().AddCharacter(new AddCharacterRequest(
                projectId,
                ParentCharacterGroupIds: [],
                new CharacterTypeInfo(CharacterType.Player, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.Public),
                FieldValues: FieldLayerContainer.Empty(projectInfo)));
            return (threadId, characterId);
        });

        var claimId = await factory.Services.RunAsAsync(playerId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<IClaimService>().AddClaimFromUser(
                characterId, "Хочу эту роль", FieldLayerContainer.Empty(projectInfo), sensitiveDataAllowed: false);
        });

        await factory.Services.RunAsAsync(otherMasterId, sp =>
            sp.AddClaimComment(claimId, parentCommentId: null, isVisibleToPlayer: true, "Комментарий второго мастера"));

        var discussionId = GetClaimDiscussionId(claimId);
        var playerCommentId = GetCommentId(discussionId, "Хочу эту роль").ShouldNotBeNull();
        var otherMasterCommentId = GetCommentId(discussionId, "Комментарий второго мастера").ShouldNotBeNull();

        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(
            factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }),
            email,
            followsRedirects: false);

        var project = projectId.Value;
        var token = await client.GetAntiforgeryTokenAsync($"{project}/forums/{threadId.ThreadId}/ViewThread");

        await PostComment("Комментарий в заявку через ручку", parentCommentId: null);
        await PostComment("Ответ игроку через ручку", playerCommentId);
        await PostComment("Ответ второму мастеру через ручку", otherMasterCommentId);

        async Task PostComment(string text, int? parentCommentId)
        {
            var created = await client.PostFormAsync(
                $"{project}/forums/createcomment",
                token,
                ("ProjectId", project.ToString()),
                ("CommentDiscussionId", discussionId.ToString()),
                ("ParentCommentId", parentCommentId?.ToString() ?? ""),
                ("CommentText", text),
                ("HideFromUser", "false"));
            created.StatusCode.ShouldBe(HttpStatusCode.Found);

            // Ручка на ошибке тоже отвечает редиректом, поэтому успех проверяем по базе.
            var commentId = GetCommentId(discussionId, text).ShouldNotBeNull();
            GetParentCommentId(commentId).ShouldBe(parentCommentId);
        }
    }

    /// <summary>
    /// После создания темы ручка уводит на неё. Раньше в маршрут уходил <see cref="ForumThreadIdentification"/>
    /// целиком, его ToString давал адрес <c>forums/forumthreadid(…)/viewthread</c>, и мастер
    /// видел 404, хотя тема создавалась.
    /// </summary>
    [Fact]
    public async Task CreateThread_RedirectsToCreatedThread()
    {
        UserIdentification masterId;
        string email;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Проект для создания темы");
        }

        var rootGroupId = await factory.Services.RunAsAsync(masterId, async sp =>
            (await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId)).GroupTree.RootGroupId);

        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(
            factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }),
            email,
            followsRedirects: false);

        var project = projectId.Value;
        var createUrl = $"{project}/roles/{rootGroupId.CharacterGroupId}/create-thread";
        var token = await client.GetAntiforgeryTokenAsync(createUrl);
        var created = await client.PostFormAsync(
            createUrl,
            token,
            ("ProjectId", project.ToString()),
            ("CharacterGroupId", rootGroupId.CharacterGroupId.ToString()),
            ("Header", "Тема через ручку"),
            ("CommentText", "Первый комментарий через ручку"),
            ("HideFromUser", "false"),
            ("EmailEverybody", "false"));
        created.StatusCode.ShouldBe(HttpStatusCode.Found);

        var threadId = GetThreadId(projectId, "Тема через ручку");
        var location = created.Headers.Location.ShouldNotBeNull().OriginalString;
        location.ShouldBe($"/{project}/forums/{threadId}/ViewThread", StringCompareShould.IgnoreCase);

        var thread = await client.GetAsync(location);
        thread.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private int GetThreadId(ProjectIdentification projectId, string header)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<ForumThread>()
            .Where(t => t.ProjectId == projectId.Value && t.Header == header)
            .Select(t => t.ForumThreadId)
            .Single();
    }

    private int GetClaimDiscussionId(ClaimIdentification claimId)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<Claim>()
            .Where(c => c.ClaimId == claimId.ClaimId)
            .Select(c => c.CommentDiscussionId)
            .Single();
    }

    private int GetDiscussionId(ForumThreadIdentification threadId)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<ForumThread>()
            .Where(t => t.ForumThreadId == threadId.ThreadId)
            .Select(t => t.CommentDiscussionId)
            .Single();
    }

    private int? GetCommentId(int discussionId, string text)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<Comment>()
            .Where(c => c.CommentDiscussionId == discussionId && c.CommentText.Text.Contents == text)
            .Select(c => (int?)c.CommentId)
            .SingleOrDefault();
    }

    private int? GetParentCommentId(int commentId)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<Comment>()
            .Where(c => c.CommentId == commentId)
            .Select(c => c.ParentCommentId)
            .Single();
    }

    private bool IsVisibleToPlayer(int commentId)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MyDbContext>().Set<Comment>()
            .Where(c => c.CommentId == commentId)
            .Select(c => c.IsVisibleToPlayer)
            .Single();
    }
}
