using JoinRpg.DomainTypes.SiteBanners;

namespace JoinRpg.Dal.Impl.Repositories;

internal class SiteBannerRepository(MyDbContext ctx) : ISiteBannerRepository
{
    public async Task<IReadOnlyCollection<SiteBannerInfo>> GetLatest(int count)
    {
        var banners = await ctx.Set<SiteBannerEntity>()
            .Include(b => b.CreatedBy)
            .OrderByDescending(b => b.SiteBannerId)
            .Take(count)
            .ToListAsync();
        return [.. banners.Select(ToInfo)];
    }

    private static SiteBannerInfo ToInfo(SiteBannerEntity banner) => new(
        new SiteBannerIdentification(banner.SiteBannerId),
        new MarkdownString(banner.Text),
        AsUtc(banner.CreatedAt),
        banner.CreatedBy.ToUserInfoHeader(),
        banner.WithdrawnAt is { } withdrawnAt ? AsUtc(withdrawnAt) : null);

    // Из БД время приходит с Kind = Unspecified, без явного смещения оно стало бы локальным
    private static DateTimeOffset AsUtc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
