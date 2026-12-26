using JoinRpg.Data.Write.Interfaces;

namespace JoinRpg.Dal.Impl.Repositories;

internal class SiteBannerWriteRepository(MyDbContext ctx) : ISiteBannerWriteRepository
{
    public Task<SiteBannerEntity?> LoadLast()
        => ctx.Set<SiteBannerEntity>().OrderByDescending(b => b.SiteBannerId).FirstOrDefaultAsync()!;

    public void Add(SiteBannerEntity banner) => ctx.Set<SiteBannerEntity>().Add(banner);
}
