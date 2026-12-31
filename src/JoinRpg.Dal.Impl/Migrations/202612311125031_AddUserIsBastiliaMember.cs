using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Признак действующего члена клуба «Бастилия»; заполняет его <c>BastiliaMembersSyncDailyJob</c>.
/// </summary>
public partial class AddUserIsBastiliaMember : DbMigration
{
    public override void Up()
    {
        // Умолчание нужно и старому коду: до выкатки новых подов он вставляет пользователей, не зная о колонке.
        AddColumn("dbo.Users", "IsBastiliaMember", c => c.Boolean(nullable: false, defaultValue: false));
    }

    public override void Down()
    {
        DropColumn("dbo.Users", "IsBastiliaMember");
    }
}
