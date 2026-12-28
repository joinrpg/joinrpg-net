using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Dal.Impl.Repositories;

internal class SiteBannerRepository(MyDbContext ctx) : ISiteBannerRepository
{
    public async Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int countPerAudience)
    {
        var forEveryone = await NewestFirst(mastersOnly: false).Take(countPerAudience).ToListAsync();
        var forMasters = await NewestFirst(mastersOnly: true).Take(countPerAudience).ToListAsync();
        return [.. forEveryone.Concat(forMasters).OrderByDescending(b => b.SiteBannerId).Select(ToInfo)];
    }

    public async Task<LastSiteBanners> GetLast()
    {
        var banners = await GetLatest(countPerAudience: 1);
        return new LastSiteBanners(banners.SingleOrDefault(b => !b.MastersOnly), banners.SingleOrDefault(b => b.MastersOnly));
    }

    private IQueryable<SiteBannerEntity> NewestFirst(bool mastersOnly)
        => ctx.Set<SiteBannerEntity>().Include(b => b.CreatedBy)
            .Where(b => b.MastersOnly == mastersOnly)
            .OrderByDescending(b => b.SiteBannerId);

    private static SiteBannerInfo ToInfo(SiteBannerEntity banner) => new(
        new SiteBannerIdentification(banner.SiteBannerId),
        new MarkdownString(banner.Text),
        banner.MastersOnly,
        AsUtc(banner.CreatedAt),
        banner.CreatedBy.ToUserInfoHeader(),
        banner.WithdrawnAt is { } withdrawnAt ? AsUtc(withdrawnAt) : null);

    // Из БД время приходит с Kind = Unspecified, без явного смещения оно стало бы локальным
    private static DateTimeOffset AsUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
