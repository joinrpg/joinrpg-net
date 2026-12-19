using System.Text.Json;
using JoinRpg.Web.Finances.Expenses;
using JoinRpg.Web.Finances.Incomes;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.Finances.Test;

/// <summary>
/// Контракт тел «факта» webapi расходов и доходов: WASM-клиент и контроллер делят один DTO, но имена
/// полей в JSON — контракт с уже загруженными в браузер клиентами. У расхода дата по-прежнему
/// <c>spentAt</c>, у дохода — <c>occurredAt</c>; копейки доезжают без потерь.
/// </summary>
public class BudgetItemActualDtoContractTest
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ExpenseActualKeepsSpentAtAndKopecks()
    {
        var json = JsonSerializer.Serialize(new ExpenseActualDto(1, 100.10m, new DateOnly(2026, 2, 15)), WebOptions);

        json.ShouldBe("""{"actualQuantity":1,"actualPrice":100.10,"spentAt":"2026-02-15"}""");
        JsonSerializer.Deserialize<ExpenseActualDto>(json, WebOptions)
            .ShouldBe(new ExpenseActualDto(1, 100.10m, new DateOnly(2026, 2, 15)));
    }

    [Fact]
    public void IncomeActualUsesOccurredAtAndKeepsKopecks()
    {
        var json = JsonSerializer.Serialize(new IncomeActualDto(2, 450.50m, new DateOnly(2026, 3, 1)), WebOptions);

        json.ShouldBe("""{"actualQuantity":2,"actualPrice":450.50,"occurredAt":"2026-03-01"}""");
        JsonSerializer.Deserialize<IncomeActualDto>(json, WebOptions)
            .ShouldBe(new IncomeActualDto(2, 450.50m, new DateOnly(2026, 3, 1)));
    }
}
