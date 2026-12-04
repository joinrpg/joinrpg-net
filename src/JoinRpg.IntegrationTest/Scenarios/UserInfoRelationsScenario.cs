using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Users;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.Projects;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Связи пользователя (заявки, доступы к проектам) и внешние логины доезжают из базы в профиль.
/// </summary>
/// <remarks>
/// Раньше всё это грузилось одной проекцией с тремя коллекциями, и EF6 раскладывал её
/// в UNION ALL ×3 с memory grant до 190 МБ (#6350). Теперь профиль плоский, а логины, заявки
/// и доступы — отдельными запросами; тест сторожит, что при разбиении ничего не потерялось
/// и не перепуталось между пользователями. Проверять это юнит-тестом нельзя — нужна БД.
/// </remarks>
public class UserInfoRelationsScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task GetUserInfoExtended_ReturnsActiveClaimsAndProjects()
    {
        var masterId = await CreateUser();
        var playerId = await CreateUser();
        var projectId = await CreateProject(masterId);
        var claimId = await AddClaim(playerId, await AddCharacter(masterId, projectId));

        // Отклонённая заявка в активные не попадает.
        var declinedClaimId = await AddClaim(playerId, await AddCharacter(masterId, projectId));
        await factory.Services.RunAsAsync(playerId, sp =>
            sp.GetRequiredService<IClaimService>().DeclineByPlayer(declinedClaimId, "Передумал"));

        // Закрытый проект мастера остаётся в AllProjects, но не в ActiveProjects.
        var closedProjectId = await CreateProject(masterId);
        await factory.Services.RunAsAsync(masterId, sp =>
            sp.GetRequiredService<IProjectService>().CloseProject(closedProjectId, publishPlot: false));

        using var scope = factory.Services.CreateScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var master = await userRepository.GetRequiredUserInfoExtended(masterId);
        master.ActiveProjects.ShouldBe([projectId]);
        master.AllProjects.ShouldBe([projectId, closedProjectId], ignoreOrder: true);
        master.ActiveClaims.ShouldBeEmpty();

        var player = await userRepository.GetRequiredUserInfoExtended(playerId);
        player.ActiveClaims.Select(c => c.ClaimId).ShouldBe([claimId]);
        player.ActiveProjects.ShouldBeEmpty();

        // Мастер видит профиль игрока, подавшего заявку в его проект.
        player.GetAccess(master).ShouldBe(UserProfileAccessReason.Master);
    }

    [Fact]
    public async Task GetUserInfos_DistributesExternalLoginsByUser()
    {
        var withTelegram = await CreateUser();
        var withVk = await CreateUser();
        var withoutLogins = await CreateUser();
        const long telegramChatId = 100500;
        const long vkId = 200600;
        await WithDb(db =>
        {
            _ = db.Set<UserExternalLogin>().Add(new UserExternalLogin { UserId = withTelegram.Value, Provider = UserExternalLogin.TelegramProvider, Key = telegramChatId.ToString() });
            _ = db.Set<UserExternalLogin>().Add(new UserExternalLogin { UserId = withVk.Value, Provider = UserExternalLogin.VkProvider, Key = vkId.ToString() });
        });

        using var scope = factory.Services.CreateScope();
        var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        var users = (await userRepository.GetUserInfos([withTelegram, withVk, withoutLogins]))
            .ToDictionary(u => u.UserId);

        users.Count.ShouldBe(3);

        users[withTelegram].Social.Telegram.ShouldNotBeNull().ChatId.ShouldBe(new TelegramChatId(telegramChatId));
        users[withTelegram].Social.Vk.ShouldBeNull();

        users[withVk].Social.Telegram.ShouldBeNull();
        users[withVk].Social.Vk.ShouldNotBeNull().Link.ShouldBe(new Uri($"https://vk.com/id{vkId}"));

        users[withoutLogins].Social.SocialLinks.ShouldBeEmpty();
    }

    private async Task WithDb(Action<MyDbContext> action)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
        action(db);
        _ = await db.SaveChangesAsync();
    }

    private async Task<UserIdentification> CreateUser()
    {
        using var scope = factory.Services.CreateScope();
        return await TestUserProjectHelpers.CreateTestUserAsync(scope.ServiceProvider);
    }

    private async Task<ProjectIdentification> CreateProject(UserIdentification ownerId)
    {
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, ownerId);
        }
        await factory.Services.RunAsAsync(ownerId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            await sp.GetRequiredService<IProjectService>().SetClaimSettings(
                projectId,
                projectInfo.ClaimSettings with { AutoAcceptClaims = false, IsAcceptingClaims = true });
        });
        return projectId;
    }

    private Task<CharacterIdentification> AddCharacter(UserIdentification masterId, ProjectIdentification projectId)
        => factory.Services.RunAsAsync(masterId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);
            return await sp.GetRequiredService<ICharacterService>().AddCharacter(new AddCharacterRequest(
                projectId,
                ParentCharacterGroupIds: [],
                new CharacterTypeInfo(CharacterType.Player, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.Public),
                FieldValues: FieldLayerContainer.Empty(projectInfo)));
        });

    private Task<ClaimIdentification> AddClaim(UserIdentification playerId, CharacterIdentification characterId)
        => factory.Services.RunAsAsync(playerId, async sp =>
        {
            var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(characterId.ProjectId);
            return await sp.GetRequiredService<IClaimService>().AddClaimFromUser(
                characterId, "Хочу эту роль", FieldLayerContainer.Empty(projectInfo), sensitiveDataAllowed: false);
        });
}
