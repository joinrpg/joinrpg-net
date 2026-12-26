namespace JoinRpg.Web.Plots.Folders;

/// <summary>
/// Краткое содержание сюжета для показа в списке.
/// </summary>
/// <param name="Html">Готовый HTML: markdown рендерит и очищает сервер.</param>
/// <param name="IsLong">Текст длинный: в списке показываем начало и кнопку «Показать полностью».</param>
public record class PlotFolderSummaryViewModel(string Html, bool IsLong);
