using JoinRpg.Dal.Impl.Repositories;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Finances;
using Shouldly;
using Xunit;

namespace JoinRpg.Dal.Impl.Test.Finances;

/// <summary>
/// Тест-страж предиката <see cref="BudgetItemPredicates.ActualSpendingInPeriod"/>.
/// </summary>
/// <remarks>
/// Предикат — единственный источник условия «фактическая трата за период» в запросе
/// <c>BudgetItemRepositoryImpl.HasActualExpensesInPeriod</c>. Перебираются все значения
/// <see cref="BudgetItemKind"/> и <see cref="BudgetItemState"/>, а не только интересные сегодня: новое значение enum
/// автоматически попадает в перебор. Плюс граничные случаи по факту и обеим
/// границам полуинтервала (нижняя включается, верхняя — нет).
/// </remarks>
public class BudgetItemPredicatesTest
{
    private static readonly DateTime From = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);

    public static TheoryData<BudgetItemKind, BudgetItemState, int?, DateTime?, bool> AllScenarios()
    {
        var data = new TheoryData<BudgetItemKind, BudgetItemState, int?, DateTime?, bool>();
        foreach (var kind in Enum.GetValues<BudgetItemKind>())
        {
            foreach (var state in Enum.GetValues<BudgetItemState>())
            {
                // Одобренный расход с заполненным фактом и датой внутри периода; доход тратой не считается
                data.Add(kind, state, 1, From.AddDays(1), kind == BudgetItemKind.Expense && state == BudgetItemState.Approved);
            }
        }

        // Одобрен, но факт не заполнен
        data.Add(BudgetItemKind.Expense, BudgetItemState.Approved, null, From.AddDays(1), false);

        // Одобрен, факт заполнен, дата не указана
        data.Add(BudgetItemKind.Expense, BudgetItemState.Approved, 1, null, false);

        // Нижняя граница: дата ровно From — входит
        data.Add(BudgetItemKind.Expense, BudgetItemState.Approved, 1, From, true);

        // Дата до периода — не входит
        data.Add(BudgetItemKind.Expense, BudgetItemState.Approved, 1, From.AddTicks(-1), false);

        // Верхняя граница: дата ровно To — не входит (полуинтервал)
        data.Add(BudgetItemKind.Expense, BudgetItemState.Approved, 1, To, false);

        // Дата в последний момент периода — входит
        data.Add(BudgetItemKind.Expense, BudgetItemState.Approved, 1, To.AddTicks(-1), true);

        return data;
    }

    [Theory]
    [MemberData(nameof(AllScenarios))]
    public void ActualSpendingInPeriod_ShouldMatchExpected(
        BudgetItemKind kind,
        BudgetItemState state,
        int? actualQuantity,
        DateTime? spentAt,
        bool expected)
    {
        var expense = new BudgetItem
        {
            ProjectId = 1,
            Kind = kind,
            State = state,
            ActualQuantity = actualQuantity,
            OccurredAt = spentAt,
        };

        var fromPredicate = BudgetItemPredicates.ActualSpendingInPeriod(From, To).Compile()(expense);

        fromPredicate.ShouldBe(expected);
    }
}
