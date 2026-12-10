using System.Data.Entity;
using System.Net;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Projects;
using JoinRpg.DomainTypes;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Web.AdminTools;
using JoinRpg.Web.ProjectCommon.KogdaIgra;
using JoinRpg.Web.ProjectCommon.Projects;

namespace JoinRpg.IntegrationTest.Scenarios;

public class KogdaIgraMissingGamesScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    // Регрессия: EF6 не умел транслировать DateTime.Add(TimeSpan) в SQL и падал
    // System.NotSupportedException на реальном запросе GetProjectsForAdmin(ActiveWithoutKogdaIgra),
    // когда у проекта была активная привязка к КогдаИгра, закончившаяся давно.
    [Fact]
    public async Task GetProjectsForAdmin_ActiveWithoutKogdaIgra_ProjectWithLongEndedActiveGame_ShouldAppearInList()
    {
        const string adminEmail = "admin-ki@example.com";

        // Активная привязка к КогдаИгра, закончившаяся 90 дней назад — как раз тот случай,
        // на котором предикат вызывал DateTime.Add(TimeSpan) при трансляции в SQL.
        var projectId = await CreateAdminAndProjectWithGameAsync(
            adminEmail,
            "Проект-сериал с давно закончившейся игрой",
            id => new KogdaIgraGame
            {
                KogdaIgraGameId = id,
                Name = "Тестовая игра КогдаИгра",
                JsonGameData = "{}",
                Active = true,
                End = DateTime.UtcNow.AddDays(-90),
                UpdateRequestedAt = DateTimeOffset.UtcNow,
                LastUpdatedAt = DateTimeOffset.UtcNow,
            });

        var projects = await GetProjectsWithoutKogdaIgraAsync(await CreateAdminClientAsync(adminEmail));

        projects.ShouldContain(p => p.ProjectId.Value == projectId.Value);
    }

    // #5969: привязку к игре, удалённой на КогдаИгре, админ видит, чтобы заменить её.
    [Fact]
    public async Task GetProjectsForAdmin_ActiveWithoutKogdaIgra_ProjectWithDeletedGame_ShouldShowDeletedLink()
    {
        const string adminEmail = "admin-ki-deleted@example.com";

        var gameId = 0;
        var projectId = await CreateAdminAndProjectWithGameAsync(
            adminEmail,
            "Проект, привязанный к удалённой игре",
            id =>
            {
                gameId = id;
                // Так игру оставляет KogdaIgraSyncService.DeleteItem: дат может и не быть.
                return new KogdaIgraGame
                {
                    KogdaIgraGameId = id,
                    Name = "Удалено " + id,
                    JsonGameData = "{}",
                    Active = false,
                    UpdateRequestedAt = DateTimeOffset.UtcNow,
                    LastUpdatedAt = DateTimeOffset.UtcNow,
                };
            });

        var client = await CreateAdminClientAsync(adminEmail);
        var projects = await GetProjectsWithoutKogdaIgraAsync(client);

        var project = projects.Single(p => p.ProjectId.Value == projectId.Value);
        project.HasDeletedKiLinks.ShouldBeTrue();
        project.DeletedKiLinks.ShouldHaveSingleItem().KogdaIgraId.Value.ShouldBe(gameId);
        project.KiLinks.ShouldBeNull();
        project.KogdaIgraIds.ShouldBeEmpty();

        // Диалог «Привязать…» отправляет KogdaIgraIds — удалённых игр там нет,
        // поэтому сохранение снимает мёртвую привязку.
        var bindResponse = await client.PostAsJsonAsync(
            "webapi/kogdaigra/UpdateBindings",
            new KogdaIgraBindViewModel(projectId, [.. project.KogdaIgraIds], DisableKogdaIgraMapping: false));
        bindResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        projects = await GetProjectsWithoutKogdaIgraAsync(client);
        projects.Single(p => p.ProjectId.Value == projectId.Value).DeletedKiLinks.ShouldBeEmpty();
    }

    private async Task<ProjectIdentification> CreateAdminAndProjectWithGameAsync(
        string adminEmail, string projectName, Func<int, KogdaIgraGame> createGame)
    {
        UserIdentification adminId;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (adminId, _) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(
                scope.ServiceProvider, adminEmail, Password);

            var myDb = scope.ServiceProvider.GetRequiredService<MyDbContext>();
            var dbAdmin = myDb.Set<JoinRpg.DataModel.User>().Include("Auth").Single(u => u.Email == adminEmail);
            dbAdmin.Auth.IsAdmin = true;
            await myDb.SaveChangesAsync();

            projectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, adminId, projectName);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var myDb = scope.ServiceProvider.GetRequiredService<MyDbContext>();
            var project = await myDb.Set<Project>()
                .Include(p => p.KogdaIgraGames)
                .Include(p => p.Details)
                .SingleAsync(p => p.ProjectId == projectId.Value);

            // Тестовый проект создаётся с ShouldNotBeOnKogdaIgra — снимаем флаг,
            // иначе предикат исключит проект независимо от игр.
            project.Details.DisableKogdaIgraMapping = false;

            project.KogdaIgraGames.Add(createGame(projectId.Value + 1_000_000));
            await myDb.SaveChangesAsync();
        }

        return projectId;
    }

    private Task<HttpClient> CreateAdminClientAsync(string adminEmail)
        => TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), adminEmail, Password);

    private static async Task<List<ProjectAdminListItemViewModel>> GetProjectsWithoutKogdaIgraAsync(HttpClient client)
    {
        var response = await client.GetAsync(
            $"webapi/projects/GetProjectsForAdmin?criteria={ProjectSelectionCriteria.ActiveWithoutKogdaIgra}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var projects = await response.Content.ReadFromJsonAsync<List<ProjectAdminListItemViewModel>>();
        projects.ShouldNotBeNull();
        return projects;
    }

    private const string Password = "Password123!";
}
