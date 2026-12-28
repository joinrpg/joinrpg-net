namespace JoinRpg.DomainTypes.SiteBanners;

/// <summary>
/// Последний баннер каждой аудитории, в том числе снятый (ADR034). <c>null</c> — таких баннеров ещё не было.
/// </summary>
public record LastSiteBanners(SiteBannerInfo? ForEveryone, SiteBannerInfo? ForMasters)
{
    public static LastSiteBanners None { get; } = new(null, null);

    public SiteBannerInfo? GetLast(bool mastersOnly) => mastersOnly ? ForMasters : ForEveryone;

    /// <summary>
    /// Неснятые баннеры, которые можно показать на странице, по убыванию приоритета: показывается первый,
    /// который не закрыт в этом браузере.
    /// </summary>
    /// <param name="isMasterPage">Страница проекта, в котором пользователь — мастер.</param>
    public IEnumerable<SiteBannerInfo> GetCurrent(bool isMasterPage)
    {
        if (isMasterPage && ForMasters is { WithdrawnAt: null })
        {
            yield return ForMasters;
        }
        if (ForEveryone is { WithdrawnAt: null })
        {
            yield return ForEveryone;
        }
    }
}
