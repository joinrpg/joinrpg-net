using System.Runtime.CompilerServices;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Interfaces;
using JoinRpg.Portal;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JoinRpg.Tools.SeedTestUsers;

/// <summary>
/// Локальный dev-инструмент: создаёт в локальных БД тестовых пользователей, тестовый проект и клиента IdPortal,
/// через которого Portal входит на localhost.
/// Не является частью JoinRpg.Portal и не разворачивается вместе с ним — запускается вручную:
/// dotnet run --project src/JoinRpg.Tools.SeedTestUsers
/// Подробности — docs/local-dev-test-users.md.
/// </summary>
internal static class Program
{
    private const string Password = "Test12345!";
    private const string AdminEmail = "admin@example.com";
    private const string MasterEmail = "master@example.com";
    private const string PlayerEmail = "player@example.com";
    private const string TestProjectName = "Тестовая песочница";

    private static async Task<int> Main()
    {
        Console.WriteLine("JoinRpg.Tools.SeedTestUsers: создание тестовых данных для локальной разработки.");

        await using var factory = new WebApplicationFactory<Startup>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseContentRoot(GetSourcePath("Web", "JoinRpg.Portal"));
                builder.ConfigureTestServices(services => services.RemoveAll<IHostedService>());
            });

        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;

        await using var idPortal = IdPortalClientSeeder.BuildHost(GetSourcePath("JoinRpg.IdPortal", "JoinRpg.IdPortal"));

        // Проверяем до первой записи и все базы: в DataProtection, например, могли бы записаться ключи
        if (!LocalDatabaseGuard.AreAllLocal(sp.GetRequiredService<IConfiguration>(), "DefaultConnection")
            || !LocalDatabaseGuard.AreAllLocal(idPortal.Configuration, "IdPortal"))
        {
            Console.Error.WriteLine("Прерываю, чтобы случайно не записать тестовые данные в чужую БД.");
            return 1;
        }

        await CreateUsersAndProjectAsync(sp);

        // Клиент нужен и тем, у кого тестовые пользователи уже есть
        await IdPortalClientSeeder.CreatePortalClientAsync(idPortal.Services);

        Console.WriteLine("Подробности — docs/local-dev-test-users.md");
        return 0;
    }

    private static async Task CreateUsersAndProjectAsync(IServiceProvider sp)
    {
        var userManager = sp.GetRequiredService<JoinUserManager>();
        if (await userManager.FindByNameAsync(MasterEmail) is not null)
        {
            Console.WriteLine($"Пользователь {MasterEmail} уже существует — тестовые пользователи и проект уже созданы.");
            return;
        }

        // Порядок важен: первый созданный в пустой БД пользователь автоматически становится
        // сайт-админом (см. MyUserStore.Common.CreateImpl), поэтому создаём admin@example.com первым.
        var adminId = await CreateUserAsync(userManager, AdminEmail);
        await EnsureSiteAdminAsync(sp, adminId);

        var masterId = await CreateUserAsync(userManager, MasterEmail);
        await CreateUserAsync(userManager, PlayerEmail);

        var projectId = await CreateProjectAsync(sp, masterId);

        Console.WriteLine();
        Console.WriteLine("Готово. Созданы тестовые пользователи (пароль у всех: " + Password + "):");
        Console.WriteLine($"  {AdminEmail} — администратор сайта");
        Console.WriteLine($"  {MasterEmail} — владелец тестового проекта «{TestProjectName}» (#{projectId.Value})");
        Console.WriteLine($"  {PlayerEmail} — обычный пользователь без прав на проект");
    }

    private static string GetSourcePath(string group, string project, [CallerFilePath] string sourceFilePath = "")
    {
        // WebApplicationFactory не умеет находить content root приложения при UseArtifactsOutput —
        // берём его напрямую из расположения этого файла в дереве исходников.
        var srcDir = Path.GetDirectoryName(Path.GetDirectoryName(sourceFilePath))!;
        return Path.Combine(srcDir, group, project);
    }

    private static async Task<UserIdentification> CreateUserAsync(JoinUserManager userManager, string email)
    {
        var identityUser = new JoinIdentityUser { UserName = email };
        var createResult = await userManager.CreateAsync(identityUser, Password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Не удалось создать тестового пользователя {email}: {string.Join(", ", createResult.Errors.Select(e => e.Description))}");
        }

        identityUser = await userManager.FindByNameAsync(email)
            ?? throw new InvalidOperationException($"Не удалось создать тестового пользователя {email}");

        var token = await userManager.GenerateEmailConfirmationTokenAsync(identityUser);
        _ = await userManager.ConfirmEmailAsync(identityUser, token);

        Console.WriteLine($"  создан пользователь {email}");

        return new UserIdentification(identityUser.Id);
    }

    private static async Task EnsureSiteAdminAsync(IServiceProvider sp, UserIdentification userId)
    {
        var unitOfWork = sp.GetRequiredService<IUnitOfWork>();
        var user = unitOfWork.GetDbSet<User>().Find(userId.Value)
            ?? throw new InvalidOperationException($"Тестовый пользователь #{userId.Value} не найден");
        user.Auth.IsAdmin = true;
        await unitOfWork.SaveChangesAsync();
    }

    private static async Task<ProjectIdentification> CreateProjectAsync(IServiceProvider sp, UserIdentification masterId)
    {
        var impersonator = sp.GetRequiredService<IImpersonateAccessor>();
        impersonator.StartImpersonate(masterId, new UserDisplayName("Тестовый Мастер", null), avatar: null, IsAdmin: false);
        try
        {
            var createProjectService = sp.GetRequiredService<ICreateProjectService>();
            var result = await createProjectService.CreateProject(
                CreateProjectRequest.Create(
                    new ProjectName(TestProjectName),
                    ProjectTypeDto.Larp,
                    null,
                    default,
                    KogdaIgraLinkChoiceDto.ShouldNotBeOnKogdaIgra,
                    null,
                    null));

            var projectId = result switch
            {
                SuccessCreateProjectResult r => r.ProjectId,
                PartiallySuccessCreateProjectResult r => r.ProjectId,
                _ => throw new InvalidOperationException($"Не удалось создать тестовый проект: {result}"),
            };

            Console.WriteLine($"  создан проект «{TestProjectName}» (#{projectId.Value})");

            return projectId;
        }
        finally
        {
            impersonator.StopImpersonate();
        }
    }
}
