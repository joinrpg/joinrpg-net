using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Вид статьи бюджета (ADR033): колонка Kind у статей и категорий. Существующие строки — расходы
/// (BudgetItemKind.Expense = 0).
/// </summary>
public partial class AddBudgetItemKind : DbMigration
{
    public override void Up()
    {
        AddColumn("dbo.BudgetCategories", "Kind", c => c.Int(nullable: false, defaultValue: 0));
        AddColumn("dbo.BudgetItems", "Kind", c => c.Int(nullable: false, defaultValue: 0));
    }

    public override void Down()
    {
        DropColumn("dbo.BudgetItems", "Kind");
        DropColumn("dbo.BudgetCategories", "Kind");
    }
}
