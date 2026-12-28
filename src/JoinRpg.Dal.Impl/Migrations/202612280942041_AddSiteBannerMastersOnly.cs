using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Баннеры только для мастеров (ADR034). Существующие баннеры — общие.
/// </summary>
public partial class AddSiteBannerMastersOnly : DbMigration
{
    public override void Up() => AddColumn("dbo.SiteBanners", "MastersOnly", c => c.Boolean(nullable: false, defaultValue: false));

    public override void Down() => DropColumn("dbo.SiteBanners", "MastersOnly");
}
