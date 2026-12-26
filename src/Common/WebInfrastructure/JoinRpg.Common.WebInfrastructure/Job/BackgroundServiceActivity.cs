using System.Diagnostics;

namespace JoinRpg.Common.WebInfrastructure.Job;

/// <summary>
/// ActivitySource для запусков фоновых джоб (имя «BackgroundJobService»). Подключать в телеметрию хоста.
/// </summary>
public static class BackgroundServiceActivity
{
    /// <summary>
    /// Имя источника активностей фоновых джоб.
    /// </summary>
    public const string ActivitySourceName = "BackgroundJobService";

    /// <summary>
    /// Источник активностей для запусков фоновых джоб.
    /// </summary>
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
}
