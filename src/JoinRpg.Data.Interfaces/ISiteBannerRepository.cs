using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Data.Interfaces;

public interface ISiteBannerRepository
{
    /// <summary>Последние <paramref name="count"/> баннеров, в том числе снятые, новые сверху.</summary>
    Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int count);
}
