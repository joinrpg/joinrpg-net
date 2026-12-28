using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Data.Interfaces;

public interface ISiteBannerRepository
{
    /// <summary>
    /// Последние баннеры, в том числе снятые, новые сверху: не больше <paramref name="countPerAudience"/> общих
    /// и столько же для мастеров.
    /// </summary>
    Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int countPerAudience);

    /// <summary>Последний баннер каждой аудитории, в том числе снятый.</summary>
    Task<LastSiteBanners> GetLast();
}
