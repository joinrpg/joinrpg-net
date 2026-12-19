namespace JoinRpg.Services.Interfaces;

/// <param name="MasterId">Мастер, понёсший расход (по умолчанию подставляет UI — текущий пользователь)</param>
/// <param name="CategoryPath">Полный путь категории через «\», «Аренда базы\Жилые корпуса»; сервис делает find-or-create</param>
/// <param name="OccurredAt">Дата расхода; может быть указана и у планового расхода (без факта)</param>
/// <param name="Description">Описание (markdown)</param>
/// <param name="ActualQuantity">Фактическое количество; задаётся только в паре с <paramref name="ActualPrice"/></param>
/// <param name="ActualPrice">Фактическая цена; задаётся только в паре с <paramref name="ActualQuantity"/></param>
public record CreateExpenseRequest(
    UserIdentification MasterId,
    string Name,
    string CategoryPath,
    int PlannedQuantity,
    decimal PlannedPrice,
    DateOnly? OccurredAt,
    MarkdownString? Description,
    int? ActualQuantity = null,
    decimal? ActualPrice = null);

/// <param name="OccurredAt">Дата расхода; может быть указана и у планового расхода (без факта)</param>
/// <param name="Description">Описание (markdown)</param>
/// <param name="ActualQuantity">Фактическое количество; задаётся только в паре с <paramref name="ActualPrice"/></param>
/// <param name="ActualPrice">Фактическая цена; задаётся только в паре с <paramref name="ActualQuantity"/></param>
public record EditExpenseRequest(
    UserIdentification MasterId,
    string Name,
    string CategoryPath,
    int PlannedQuantity,
    decimal PlannedPrice,
    DateOnly? OccurredAt,
    MarkdownString? Description,
    int? ActualQuantity = null,
    decimal? ActualPrice = null);

/// <param name="OccurredAt">Дата траты. Запись приходит телом webapi расходов как есть, поэтому в JSON
/// поле по-прежнему называется <c>spentAt</c> — как в клиентском <c>ExpenseActualDto</c>.</param>
public record ExpenseActualRequest(
    int ActualQuantity,
    decimal ActualPrice,
    [property: System.Text.Json.Serialization.JsonPropertyName("spentAt")] DateOnly OccurredAt);
