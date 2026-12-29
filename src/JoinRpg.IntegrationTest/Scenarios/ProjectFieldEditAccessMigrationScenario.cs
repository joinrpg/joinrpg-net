using System.Data.Entity.Infrastructure;
using System.Data.Entity.Migrations;
using System.Data.SqlClient;
using JoinRpg.Dal.Impl.Migrations;
using JoinRpg.IntegrationTest.TestInfrastructure;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Перевод двух флагов поля в <c>EditAccess</c> (ADR037 §6): миграция, её откат и работа старого и нового кода
/// с одной и той же схемой. База своя: откатывать миграцию в базе, с которой работает приложение, нельзя.
/// </summary>
public class ProjectFieldEditAccessMigrationScenario : IAsyncLifetime
{
    private const string PreviousMigration = "202612290635520_AddMasterExternalKeys";
    private const string Migration = "202612291717125_AddProjectFieldEditAccess";

    private string connectionString = null!;

    public async Task InitializeAsync() => connectionString = await SharedSqlServerContainer.CreateDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task FlagsBecomeEditAccess_AndBack()
    {
        MigrateTo(PreviousMigration);
        // Проект и пользователи для проверки не нужны.
        await ExecuteAsync("ALTER TABLE dbo.ProjectFields NOCHECK CONSTRAINT ALL");
        await InsertFieldAsync("да/да", ("CanPlayerEdit", 1), ("ShowOnUnApprovedClaims", 1));
        await InsertFieldAsync("да/нет", ("CanPlayerEdit", 1), ("ShowOnUnApprovedClaims", 0));
        await InsertFieldAsync("нет/да", ("CanPlayerEdit", 0), ("ShowOnUnApprovedClaims", 1));
        await InsertFieldAsync("нет/нет", ("CanPlayerEdit", 0), ("ShowOnUnApprovedClaims", 0));

        MigrateTo(Migration);

        (await GetEditAccessAsync("да/да")).ShouldBe(ProjectFieldEditAccess.Player);
        (await GetEditAccessAsync("да/нет")).ShouldBe(ProjectFieldEditAccess.PlayerAfterApproval);
        (await GetEditAccessAsync("нет/да")).ShouldBe(ProjectFieldEditAccess.MasterOnly);
        (await GetEditAccessAsync("нет/нет")).ShouldBe(ProjectFieldEditAccess.MasterOnly);

        // Старый код при выкатке ещё читает флаги, не зная о новой колонке, а новый не знает о старых.
        (await GetFlagsAsync("да/да")).ShouldBe((true, true));
        (await GetFlagsAsync("да/нет")).ShouldBe((true, false));
        await InsertFieldAsync("старый код", ("CanPlayerEdit", 1), ("ShowOnUnApprovedClaims", 1));
        (await GetEditAccessAsync("старый код")).ShouldBe(ProjectFieldEditAccess.MasterOnly);
        await InsertFieldAsync("новый код", ("EditAccess", (int)ProjectFieldEditAccess.Player));
        await InsertFieldAsync("только чтение", ("EditAccess", (int)ProjectFieldEditAccess.ReadOnly));
        await ExecuteAsync("UPDATE dbo.ProjectFields SET EditAccess = 0 WHERE FieldName = N'да/да'");

        MigrateTo(PreviousMigration);

        (await GetFlagsAsync("да/да")).ShouldBe((false, false)); // закрыто уже после миграции
        (await GetFlagsAsync("да/нет")).ShouldBe((true, false));
        (await GetFlagsAsync("новый код")).ShouldBe((true, true));
        (await GetFlagsAsync("только чтение")).ShouldBe((false, false));

        MigrateTo(Migration);

        (await GetEditAccessAsync("да/да")).ShouldBe(ProjectFieldEditAccess.MasterOnly);
        (await GetEditAccessAsync("да/нет")).ShouldBe(ProjectFieldEditAccess.PlayerAfterApproval);
        (await GetEditAccessAsync("новый код")).ShouldBe(ProjectFieldEditAccess.Player);
    }

    private void MigrateTo(string migration)
    {
        var configuration = new Configuration
        {
            TargetDatabase = new DbConnectionInfo(connectionString, "System.Data.SqlClient"),
        };
        new DbMigrator(configuration).Update(migration);
    }

    private Task InsertFieldAsync(string name, params (string Column, int Value)[] settings)
        => ExecuteAsync($"""
            INSERT INTO dbo.ProjectFields
                (FieldName, ProjectId, FieldType, IsPublic, CanPlayerView, IsActive, WasEverUsed,
                 CreatedAt, CreatedById, UpdatedAt, UpdatedById, {string.Join(", ", settings.Select(s => s.Column))})
            VALUES
                (N'{name}', 1, 0, 0, 1, 1, 0,
                 GETUTCDATE(), 1, GETUTCDATE(), 1, {string.Join(", ", settings.Select(s => s.Value))})
            """);

    private async Task<ProjectFieldEditAccess> GetEditAccessAsync(string name)
        => (ProjectFieldEditAccess)await ScalarAsync($"SELECT EditAccess FROM dbo.ProjectFields WHERE FieldName = N'{name}'");

    private async Task<(bool CanPlayerEdit, bool ShowOnUnApprovedClaims)> GetFlagsAsync(string name)
        => (await ScalarAsync($"SELECT CAST(CanPlayerEdit AS int) FROM dbo.ProjectFields WHERE FieldName = N'{name}'") == 1,
            await ScalarAsync($"SELECT CAST(ShowOnUnApprovedClaims AS int) FROM dbo.ProjectFields WHERE FieldName = N'{name}'") == 1);

    private async Task ExecuteAsync(string sql)
    {
        using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using var command = new SqlCommand(sql, connection);
        _ = await command.ExecuteNonQueryAsync();
    }

    private async Task<int> ScalarAsync(string sql)
    {
        using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using var command = new SqlCommand(sql, connection);
        return (int)(await command.ExecuteScalarAsync()).ShouldNotBeNull();
    }
}
