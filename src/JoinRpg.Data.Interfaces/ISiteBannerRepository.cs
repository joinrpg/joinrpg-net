using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Data.Interfaces;

public interface ISiteBannerRepository
{
    /// <summary>Последние <paramref name="count"/> баннеров, в том числе снятые, новые сверху.</summary>
    Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int count);

    /// <summary>Последний баннер, в том числе снятый. <c>null</c> — баннеров ещё не было.</summary>
    Task<SiteBannerInfo?> GetLast();
}
