using JoinRpg.Data.Write.Interfaces;

namespace JoinRpg.Dal.Impl.Repositories;

internal class SiteBannerWriteRepository(MyDbContext ctx) : ISiteBannerWriteRepository
{
    public Task<SiteBannerEntity?> LoadLast(bool mastersOnly)
        => ctx.Set<SiteBannerEntity>()
            .Where(b => b.MastersOnly == mastersOnly)
            .OrderByDescending(b => b.SiteBannerId)
            .FirstOrDefaultAsync()!;

    public void Add(SiteBannerEntity banner) => ctx.Set<SiteBannerEntity>().Add(banner);
}
