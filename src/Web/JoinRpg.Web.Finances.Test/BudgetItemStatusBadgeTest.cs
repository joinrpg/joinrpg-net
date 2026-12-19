using Bunit;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Web.Finances.BudgetItems;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

/// <summary>Бейдж статуса статьи: у расхода — статус с согласованием, у дохода — без него, свои подписи и цвета.</summary>
public class BudgetItemStatusBadgeTest : BunitContext
{
    [Theory]
    [InlineData(BudgetItemKind.Expense, BudgetItemStateView.Approved, true, "Потрачен", "join-badge join-badge--success")]
    [InlineData(BudgetItemKind.Expense, BudgetItemStateView.Rejected, false, "Удален", "join-badge")]
    [InlineData(BudgetItemKind.Income, BudgetItemStateView.Approved, false, "Запланирован", "join-badge join-badge--info")]
    [InlineData(BudgetItemKind.Income, BudgetItemStateView.Approved, true, "Получен", "join-badge join-badge--success")]
    [InlineData(BudgetItemKind.Income, BudgetItemStateView.Rejected, true, "Удалён", "join-badge")]
    public void RendersStatusOfKind(BudgetItemKind kind, BudgetItemStateView state, bool hasActualCost, string displayName, string cssClass)
    {
        var cut = Render<BudgetItemStatusBadge>(p => p
            .Add(x => x.Kind, kind)
            .Add(x => x.State, state)
            .Add(x => x.HasActualCost, hasActualCost));

        var badge = cut.Find("span.join-badge");
        badge.TextContent.Trim().ShouldBe(displayName);
        badge.ClassName.ShouldBe(cssClass);
    }
}
