using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Баннеры — объявления администрации на всех страницах сайта (ADR034).
/// </summary>
public partial class AddSiteBanners : DbMigration
{
    public override void Up()
    {
        CreateTable(
            "dbo.SiteBanners",
            c => new
            {
                SiteBannerId = c.Int(nullable: false, identity: true),
                Text = c.String(nullable: false, maxLength: 1000),
                CreatedAt = c.DateTime(nullable: false),
                CreatedById = c.Int(nullable: false),
                WithdrawnAt = c.DateTime(),
            })
            .PrimaryKey(t => t.SiteBannerId)
            .ForeignKey("dbo.Users", t => t.CreatedById)
            .Index(t => t.CreatedById);
    }

    public override void Down()
    {
        DropForeignKey("dbo.SiteBanners", "CreatedById", "dbo.Users");
        DropIndex("dbo.SiteBanners", ["CreatedById"]);
        DropTable("dbo.SiteBanners");
    }
}
