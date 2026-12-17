namespace JoinRpg.Dal.Impl.Migrations;

using System.Data.Entity.Migrations;

/// <summary>
/// Удаляет флаг «Разрешить выпуск вторыми ролями»: его не проверяли ни интерфейс, ни сервис, вторая
/// роль доступна всегда (#4744).
/// </summary>
public partial class RemoveAllowSecondRoles : DbMigration
{
    public override void Up() => DropColumn("dbo.ProjectDetails", "AllowSecondRoles");

    public override void Down()
        => AddColumn("dbo.ProjectDetails", "AllowSecondRoles", c => c.Boolean(nullable: false, defaultValue: false));
}
