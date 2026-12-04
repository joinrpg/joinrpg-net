namespace JoinRpg.Dal.Impl.Repositories;

/// <summary>
/// Предикат для фильтрации проектов, нуждающихся в привязке к КогдаИгра, разделён на две части (#6352):
/// SQL-часть (<see cref="SqlPart"/>) отбирает кандидатов без агрегации дат по таблицам активности,
/// in-memory часть (<see cref="NeedsBindingAfterGame"/>) проверяет зазор между концом последней
/// игры и последней активностью уже по точным датам, досчитанным для кандидатов.
///
/// Проект попадает в выборку если:
/// 1. Проект активен и не отключена привязка к КогдаИгра
/// 2. Нет активных КИ-привязок вообще, ИЛИ
///    все привязанные КИ-игры уже завершились (End &lt; now, End не пустой) И проект продолжает
///    обновляться заметно позже завершения последней игры (&gt;60 дней после её End) —
///    просто активность сразу после конца игры (пост-обработка) сигналом не считается.
/// </summary>
internal static class KogdaIgraMissingGamesPredicate
{
    private const int GapDays = 60;

    /// <summary>
    /// SQL-часть: активен, привязка к КогдаИгра не отключена, нет активной КИ-игры,
    /// которая ещё не закончилась (End не задан или End &gt;= now). Транслируется EF6 —
    /// используется прямо в .Where() по AsExpandable-запросу, см. docs/linq-queries.md.
    /// </summary>
    public static Expression<Func<Project, bool>> SqlPart(DateTime now) =>
        project =>
            project.Active &&
            !project.Details.DisableKogdaIgraMapping &&
            !project.KogdaIgraGames.Any(g => g.Active && (g.End == null || g.End >= now));

    /// <summary>
    /// In-memory часть: проект обновлялся больше чем через 60 дней после конца последней
    /// активной КИ-игры. Сравнение по календарным датам — как DbFunctions.DiffDays
    /// в прежнем SQL-варианте, время суток не учитывается.
    /// </summary>
    public static bool NeedsBindingAfterGame(DateTime lastUpdated, DateTime lastActiveGameEnd)
        => (lastUpdated.Date - lastActiveGameEnd.Date).Days > GapDays;
}
