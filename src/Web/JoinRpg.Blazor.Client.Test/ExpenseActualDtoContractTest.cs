using System.Text.Json;
using JoinRpg.Blazor.Client.ApiClients;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

/// <summary>
/// Контракт фактической траты: <see cref="ExpenseActualDto"/> — тело <c>POST webapi/{projectId}/expenses/SetActual</c>,
/// его принимают и клиент, и серверный контроллер. JSON-имена полей — контракт webapi: переименование
/// свойства молча сломает уже загруженных WASM-клиентов и внешних вызывающих. Копейки должны доезжать без потерь.
/// </summary>
public class ExpenseActualDtoContractTest
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Json_HasContractPropertyNames()
    {
        var json = JsonSerializer.SerializeToElement(new ExpenseActualDto(1, 100.10m, new DateOnly(2026, 2, 15)), WebOptions);

        json.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["actualQuantity", "actualPrice", "spentAt"], ignoreOrder: true);
    }

    [Fact]
    public void ContractJson_WithKopecks_Deserializes()
    {
        const string json = """{"actualQuantity":1,"actualPrice":100.10,"spentAt":"2026-02-15"}""";

        var dto = JsonSerializer.Deserialize<ExpenseActualDto>(json, WebOptions);

        dto.ShouldBe(new ExpenseActualDto(1, 100.10m, new DateOnly(2026, 2, 15)));
    }
}
