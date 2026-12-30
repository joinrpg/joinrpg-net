namespace JoinRpg.Dal.Impl.Migrations;

using System.Data.Entity.Migrations;

/// <summary>
/// Делает публичными поля с именем персонажа в неархивных проектах. До 2026-10-30 сайт не проверял, что такое поле
/// публичное (#965), хотя само имя показывает всем посетителям. Модель не меняется.
/// </summary>
/// <remarks>
/// Архив не трогаем: кое-где значение поля отличается от показываемого имени, и оно открылось бы посетителям. Откатывать
/// нечего: прежний код тоже требует публичности от новых полей-имён.
/// </remarks>
public partial class MakeCharacterNameFieldsPublic : DbMigration
{
    public override void Up()
        => Sql("""
            UPDATE f
            SET IsPublic = 1, CanPlayerView = 1
            FROM dbo.ProjectFields f
            JOIN dbo.ProjectDetails d ON d.CharacterNameField_ProjectFieldId = f.ProjectFieldId
            JOIN dbo.Projects p ON p.ProjectId = d.ProjectId
            WHERE p.Active = 1 AND f.IsPublic = 0
            """);

    public override void Down()
    {
    }
}
