using System.Data.Entity.Migrations;

namespace JoinRpg.Dal.Impl.Migrations;

/// <summary>
/// Расходы становятся статьями бюджета (ADR033): переименование таблиц, колонок, внешних ключей
/// и индексов без переноса данных. RenameTable переименовывает только первичный ключ, поэтому
/// внешние ключи переименовываются через sp_rename, а индекс по переименованной колонке — RenameIndex:
/// имена должны совпасть с теми, что EF6 сгенерировал бы для новой модели.
/// </summary>
public partial class RenameExpensesToBudgetItems : DbMigration
{
    private static readonly (string Old, string New)[] ForeignKeys =
    [
        ("FK_dbo.ExpenseCategories_dbo.ExpenseCategories_ParentCategoryId", "FK_dbo.BudgetCategories_dbo.BudgetCategories_ParentCategoryId"),
        ("FK_dbo.ExpenseCategories_dbo.Projects_ProjectId", "FK_dbo.BudgetCategories_dbo.Projects_ProjectId"),
        ("FK_dbo.Expenses_dbo.ExpenseCategories_CategoryId", "FK_dbo.BudgetItems_dbo.BudgetCategories_CategoryId"),
        ("FK_dbo.Expenses_dbo.Users_CreatedById", "FK_dbo.BudgetItems_dbo.Users_CreatedById"),
        ("FK_dbo.Expenses_dbo.Users_MasterId", "FK_dbo.BudgetItems_dbo.Users_MasterId"),
        ("FK_dbo.Expenses_dbo.Projects_ProjectId", "FK_dbo.BudgetItems_dbo.Projects_ProjectId"),
        ("FK_dbo.Expenses_dbo.Users_UpdatedById", "FK_dbo.BudgetItems_dbo.Users_UpdatedById"),
        ("FK_dbo.ExpenseApprovals_dbo.Users_ApprovedById", "FK_dbo.BudgetItemApprovals_dbo.Users_ApprovedById"),
        ("FK_dbo.ExpenseApprovals_dbo.Expenses_ExpenseId", "FK_dbo.BudgetItemApprovals_dbo.BudgetItems_BudgetItemId"),
    ];

    public override void Up()
    {
        RenameTable("dbo.ExpenseCategories", "BudgetCategories");
        RenameTable("dbo.Expenses", "BudgetItems");
        RenameTable("dbo.ExpenseApprovals", "BudgetItemApprovals");

        RenameColumn("dbo.BudgetCategories", "ExpenseCategoryId", "BudgetCategoryId");
        RenameColumn("dbo.BudgetItems", "ExpenseId", "BudgetItemId");
        RenameColumn("dbo.BudgetItems", "SpentAt", "OccurredAt");
        RenameColumn("dbo.BudgetItemApprovals", "ExpenseApprovalId", "BudgetItemApprovalId");
        RenameColumn("dbo.BudgetItemApprovals", "ExpenseId", "BudgetItemId");

        RenameIndex("dbo.BudgetItemApprovals", "IX_ExpenseId", "IX_BudgetItemId");

        foreach (var (oldName, newName) in ForeignKeys)
        {
            RenameConstraint(oldName, newName);
        }
    }

    public override void Down()
    {
        foreach (var (oldName, newName) in ForeignKeys)
        {
            RenameConstraint(newName, oldName);
        }

        RenameIndex("dbo.BudgetItemApprovals", "IX_BudgetItemId", "IX_ExpenseId");

        RenameColumn("dbo.BudgetItemApprovals", "BudgetItemId", "ExpenseId");
        RenameColumn("dbo.BudgetItemApprovals", "BudgetItemApprovalId", "ExpenseApprovalId");
        RenameColumn("dbo.BudgetItems", "OccurredAt", "SpentAt");
        RenameColumn("dbo.BudgetItems", "BudgetItemId", "ExpenseId");
        RenameColumn("dbo.BudgetCategories", "BudgetCategoryId", "ExpenseCategoryId");

        RenameTable("dbo.BudgetItemApprovals", "ExpenseApprovals");
        RenameTable("dbo.BudgetItems", "Expenses");
        RenameTable("dbo.BudgetCategories", "ExpenseCategories");
    }

    private void RenameConstraint(string oldName, string newName)
        => Sql($"EXEC sp_rename N'[dbo].[{oldName}]', N'{newName}', N'OBJECT'");
}
