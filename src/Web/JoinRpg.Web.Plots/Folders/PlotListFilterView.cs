using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Web.Plots.Folders;

/// <summary>Какие сюжеты показывать в списке.</summary>
/// <remarks>Имена значений попадают в адрес страницы, а 301 на него кеширует браузер — не переименовывать.</remarks>
public enum PlotListFilterView
{
    [Display(Name = "Все")]
    All,
    [Display(Name = "Неготовые")]
    InWork,
    [Display(Name = "Готовые")]
    Ready,
}

/// <summary>Фильтр списка сюжетов в адресе страницы. «Все» в адрес не пишется.</summary>
public static class PlotListFilterQuery
{
    /// <summary>Имя параметра; так же называются параметры action в PlotListController.</summary>
    public const string ParameterName = "status";

    /// <summary>Значение параметра; <c>null</c> — параметра в адресе быть не должно.</summary>
    public static string? ToValue(PlotListFilterView filter) => filter == PlotListFilterView.All ? null : filter.ToString();

    public static bool Matches(this PlotListFilterView filter, PlotStatus status) => filter switch
    {
        PlotListFilterView.All => true,
        PlotListFilterView.InWork => status is PlotStatus.InWork or PlotStatus.HasNewVersion,
        PlotListFilterView.Ready => status == PlotStatus.Completed,
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null),
    };
}
