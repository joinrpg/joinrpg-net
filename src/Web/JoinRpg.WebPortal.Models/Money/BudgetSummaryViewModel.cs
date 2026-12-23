using JoinRpg.DomainTypes.Finances;

namespace JoinRpg.Web.Models;

/// <summary>Строка сводки статей бюджета по категории. У доходов «одобрено» — «не удалён»,
/// а <see cref="ProposedCost"/> всегда 0: доход не бывает на рассмотрении (ADR033 §4).</summary>
public record BudgetSummaryRow(
    string CategoryPath,
    decimal ApprovedPlannedCost,
    decimal ApprovedActualCost,
    decimal ProposedCost,
    bool IsTotal = false);

/// <summary>
/// Блок расходов (ADR030) или доходов (ADR033 §5) в финансовой сводке проекта: суммы по категориям
/// в разрезе состояний согласования. Отклонённые расходы и удалённые доходы ни в одну сумму не входят.
/// Последняя строка — «Итого»: суммы посчитаны по статьям напрямую, чтобы агрегация подкатегорий
/// в родителей не давала двойного счёта.
/// </summary>
public class BudgetSummaryViewModel
{
    public BudgetItemKind Kind { get; }

    public IReadOnlyCollection<BudgetSummaryRow> Rows { get; }

    internal BudgetSummaryViewModel(BudgetItemKind kind, IReadOnlyCollection<BudgetSummaryRow> rows)
    {
        Kind = kind;
        Rows = rows;
    }
}

public static class BudgetSummaryBuilder
{
    /// <summary>
    /// Сводка статей одного вида. Формулы общие для обоих видов: план — плановая сумма одобренных
    /// (у дохода — неудалённых, доход сразу <see cref="BudgetItemState.Approved"/>), факт —
    /// <see cref="BudgetItemInfo.ActualBalanceEffect"/>, «на рассмотрении» —
    /// <see cref="BudgetItemInfo.PlannedBalanceEffect"/> статей в <see cref="BudgetItemState.Proposed"/>
    /// (у доходов таких нет, и эффект у них 0).
    /// </summary>
    public static BudgetSummaryViewModel Build(BudgetItemKind kind, IReadOnlyCollection<BudgetItemInfo> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Any(item => item.Kind != kind))
        {
            throw new ArgumentException($"В сводку вида {kind} переданы статьи другого вида", nameof(items));
        }

        // Строка выводится, только если в категорию что-то входит: суммы категории включают
        // весь подкатегорный поддерево, поэтому «входит» — в любую подкатегорию. Отклонённые
        // расходы и удалённые доходы не дают ни одной суммы (эффекты состояний — в доменном типе
        // BudgetItemInfo), поэтому категории только из них отсекаются общим фильтром строк, где все
        // суммы нулевые. Ключ — CategoryId листа префикса: категории с одинаковым именем, но разными id
        // — разные строки.
        var sums = new Dictionary<BudgetCategoryIdentification, (string Path, decimal Planned, decimal Actual, decimal Proposed)>();
        foreach (var item in items)
        {
            var segments = item.CategoryPath.ToArray();
            for (var length = 1; length <= segments.Length; length++)
            {
                var key = segments[length - 1].CategoryId;
                var sum = sums.TryGetValue(key, out var existing)
                    ? existing
                    : (Path: string.Join("\\", segments.Take(length).Select(s => s.Name)), Planned: 0m, Actual: 0m, Proposed: 0m);
                sum.Actual += item.ActualBalanceEffect;
                if (item.State == BudgetItemState.Approved)
                {
                    sum.Planned += item.PlannedCost;
                }

                if (item.State == BudgetItemState.Proposed)
                {
                    sum.Proposed += item.PlannedBalanceEffect;
                }

                sums[key] = sum;
            }
        }

        var rows = sums
            .Select(s => new BudgetSummaryRow(
                s.Value.Path,
                ApprovedPlannedCost: s.Value.Planned,
                ApprovedActualCost: s.Value.Actual,
                ProposedCost: s.Value.Proposed))
            .Where(r => r.ApprovedPlannedCost != 0 || r.ApprovedActualCost != 0 || r.ProposedCost != 0)
            .OrderBy(r => r.CategoryPath)
            .ToArray();

        // «Итого» считаем по статьям напрямую, а не суммируя строки: суммы строк включают
        // поддерево, и сумма строк дала бы двойной счёт.
        return new BudgetSummaryViewModel(
            kind,
            [.. rows, new BudgetSummaryRow(
                "Итого",
                ApprovedPlannedCost: items.Where(e => e.State == BudgetItemState.Approved).Sum(e => e.PlannedCost),
                ApprovedActualCost: items.Sum(e => e.ActualBalanceEffect),
                ProposedCost: items.Where(e => e.State == BudgetItemState.Proposed).Sum(e => e.PlannedBalanceEffect),
                IsTotal: true)]);
    }
}
