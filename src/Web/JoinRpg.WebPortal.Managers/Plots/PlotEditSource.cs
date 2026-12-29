namespace JoinRpg.WebPortal.Managers.Plots;

/// <summary>Откуда правят сюжет. От этого зависит, пометит ли сервер краткое содержание.</summary>
public enum PlotEditSource
{
    /// <summary>Инструмент MCP: текст написала модель, поэтому ставится <see cref="PlotSummaryMark.Text"/>.</summary>
    Mcp,

    /// <summary>Внешняя система через x-game-api. Пометки нет.</summary>
    XGameApi,
}
