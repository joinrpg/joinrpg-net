namespace JoinRpg.Dal.Impl.Migrations;

using System.Data.Entity.Migrations;

/// <summary>
/// Композитные индексы (ProjectId, дата последнего обновления) для шести таблиц активности
/// проекта — под переписанные запросы даты последнего обновления (#6352): EXISTS-проверки
/// и точечные MAX по конкретным проектам. Без них каждая проверка сканирует все строки
/// проекта по одиночному IX_ProjectId.
/// </summary>
/// <remarks>
/// В модели EF6 индексы не добавляются (снапшот не меняется), создаются сырым SQL — как
/// рукотворный покрывающий индекс в миграции 202609271200000_LegalizeCharactersCoveringIndex.
/// Существующие одиночные IX_ProjectId не удаляются: на них завязаны внешние ключи.
/// </remarks>
public partial class AddProjectActivityIndexes : DbMigration
{
    public override void Up()
    {
        Sql(CreateIndex("IX_Comments_ProjectId_LastEditTime", "Comments", "LastEditTime"));
        Sql(CreateIndex("IX_Characters_ProjectId_UpdatedAt", "Characters", "UpdatedAt"));
        Sql(CreateIndex("IX_CharacterGroups_ProjectId_UpdatedAt", "CharacterGroups", "UpdatedAt"));
        Sql(CreateIndex("IX_PlotFolders_ProjectId_ModifiedDateTime", "PlotFolders", "ModifiedDateTime"));
        Sql(CreateIndex("IX_PlotElements_ProjectId_ModifiedDateTime", "PlotElements", "ModifiedDateTime"));
        Sql(CreateIndex("IX_Claims_ProjectId_LastUpdateDateTime", "Claims", "LastUpdateDateTime"));
    }

    public override void Down()
    {
        Sql(DropIndex("IX_Comments_ProjectId_LastEditTime", "Comments"));
        Sql(DropIndex("IX_Characters_ProjectId_UpdatedAt", "Characters"));
        Sql(DropIndex("IX_CharacterGroups_ProjectId_UpdatedAt", "CharacterGroups"));
        Sql(DropIndex("IX_PlotFolders_ProjectId_ModifiedDateTime", "PlotFolders"));
        Sql(DropIndex("IX_PlotElements_ProjectId_ModifiedDateTime", "PlotElements"));
        Sql(DropIndex("IX_Claims_ProjectId_LastUpdateDateTime", "Claims"));
    }

    private static string CreateIndex(string indexName, string table, string dateColumn) => $"""
        IF NOT EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE name = '{indexName}' AND object_id = OBJECT_ID('dbo.{table}'))
            CREATE NONCLUSTERED INDEX [{indexName}]
            ON [dbo].[{table}] ([ProjectId], [{dateColumn}]);
        """;

    private static string DropIndex(string indexName, string table) => $"""
        IF EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE name = '{indexName}' AND object_id = OBJECT_ID('dbo.{table}'))
            DROP INDEX [{indexName}] ON [dbo].[{table}];
        """;
}
