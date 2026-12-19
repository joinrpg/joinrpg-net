using JoinRpg.Markdown;
using JoinRpg.Services.Interfaces;

namespace JoinRpg.Web.Models.Exporters;

/// <summary>
/// Экспорт доходов проекта (ADR033) в Excel/CSV: колонки повторяют грид страницы «Доходы»,
/// план и факт — отдельными колонками (количество и цена), как в форме дохода.
/// </summary>
public class IncomeExporter(IUriService uriService) : CustomExporter<IncomeExportItem>(uriService)
{
    public override IEnumerable<ITableColumn> ParseColumns()
    {
        yield return IntColumn(x => x.Id);
        yield return StringColumn(x => x.CategoryPath);
        yield return StringColumn(x => x.Name);
        yield return StringColumn(x => x.MasterName);
        yield return IntColumn(x => x.PlannedQuantity);
        yield return DecimalColumn(x => x.PlannedPrice);
        yield return NullableIntColumn(x => x.ActualQuantity);
        yield return NullableDecimalColumn(x => x.ActualPrice);
        yield return StringColumn(x => x.Status);
        yield return DateOnlyColumn(x => x.OccurredAt);
        yield return ComplexElementMemberColumn(x => x.Description, (MarkdownString description) => description.ToPlainTextWithoutHtmlEscape(), "Описание");
    }
}

/// <summary>Строка выгрузки дохода: плоская DTO — то, что видно в гриде, плюс id и описание.</summary>
public record IncomeExportItem(
    [property: Display(Name = "ID")] int Id,
    [property: Display(Name = "Категория")] string CategoryPath,
    [property: Display(Name = "Название")] string Name,
    [property: Display(Name = "Мастер")] string MasterName,
    [property: Display(Name = "Количество (план)")] int PlannedQuantity,
    [property: Display(Name = "Цена (план)")] decimal PlannedPrice,
    [property: Display(Name = "Количество (факт)")] int? ActualQuantity,
    [property: Display(Name = "Цена (факт)")] decimal? ActualPrice,
    [property: Display(Name = "Состояние")] string Status,
    [property: Display(Name = "Дата получения")] DateOnly? OccurredAt,
    [property: Display(Name = "Описание")] MarkdownString? Description);
