using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Ключи мастера для внешних приложений (ADR019, §4). У существующих мастеров ключей нет.
/// </summary>
public partial class AddMasterExternalKeys : DbMigration
{
    public override void Up() => AddColumn("dbo.ProjectAcls", "ExternalKeysJson", c => c.String(nullable: false, defaultValue: "[]"));

    public override void Down() => DropColumn("dbo.ProjectAcls", "ExternalKeysJson");
}
