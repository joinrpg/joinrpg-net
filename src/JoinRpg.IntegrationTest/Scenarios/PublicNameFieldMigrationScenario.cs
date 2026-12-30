using System.Data.Entity.Infrastructure;
using System.Data.Entity.Migrations;
using System.Data.SqlClient;
using JoinRpg.Dal.Impl.Migrations;
using JoinRpg.IntegrationTest.TestInfrastructure;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Миграция делает публичными поля-имена (#965) только в неархивных проектах и не трогает остальные поля. База своя:
/// данные нужны до миграции.
/// </summary>
public class PublicNameFieldMigrationScenario
{
    private const string PreviousMigration = "202612291717125_AddProjectFieldEditAccess";
    private const string Migration = "202612301100000_MakeCharacterNameFieldsPublic";

    [Fact]
    public async Task OnlyNameFieldsOfActiveProjectsBecomePublic()
    {
        var connectionString = await SharedSqlServerContainer.CreateDatabaseAsync();
        var migrator = new DbMigrator(new Configuration
        {
            TargetDatabase = new DbConnectionInfo(connectionString, "System.Data.SqlClient"),
        });
        migrator.Update(PreviousMigration);

        using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        using (var insert = new SqlCommand("""
            ALTER TABLE dbo.ProjectFields NOCHECK CONSTRAINT ALL; -- пользователи для проверки не нужны
            SET IDENTITY_INSERT dbo.Projects ON;
            INSERT INTO dbo.Projects (ProjectId, ProjectName, CreatedDate, Active)
            VALUES (1, N'Активный', GETUTCDATE(), 1), (2, N'Архивный', GETUTCDATE(), 0);
            SET IDENTITY_INSERT dbo.Projects OFF;
            SET IDENTITY_INSERT dbo.ProjectFields ON;
            INSERT INTO dbo.ProjectFields
                (ProjectFieldId, ProjectId, FieldName, FieldType, IsPublic, CanPlayerView, IsActive, WasEverUsed,
                 CreatedAt, CreatedById, UpdatedAt, UpdatedById)
            VALUES
                (11, 1, N'Имя', 0, 0, 0, 1, 1, GETUTCDATE(), 1, GETUTCDATE(), 1),
                (12, 1, N'Тайна', 0, 0, 0, 1, 1, GETUTCDATE(), 1, GETUTCDATE(), 1),
                (21, 2, N'Имя', 0, 0, 0, 1, 1, GETUTCDATE(), 1, GETUTCDATE(), 1);
            SET IDENTITY_INSERT dbo.ProjectFields OFF;
            INSERT INTO dbo.ProjectDetails (ProjectId, CharacterNameField_ProjectFieldId) VALUES (1, 11), (2, 21);
            """, connection))
        {
            _ = await insert.ExecuteNonQueryAsync();
        }

        migrator.Update(Migration);

        var visible = new List<int>();
        using var select = new SqlCommand(
            "SELECT ProjectFieldId FROM dbo.ProjectFields WHERE IsPublic = 1 AND CanPlayerView = 1", connection);
        using var reader = await select.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            visible.Add(reader.GetInt32(0));
        }
        visible.ShouldBe([11]);
    }
}
