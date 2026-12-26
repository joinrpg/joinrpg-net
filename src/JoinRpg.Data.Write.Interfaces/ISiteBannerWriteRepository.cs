using JoinRpg.DataModel;

namespace JoinRpg.Data.Write.Interfaces;

public interface ISiteBannerWriteRepository
{
    /// <summary>
    /// Последний баннер, в том числе снятый. Изменения сохраняет <see cref="IUnitOfWork.SaveChangesAsync"/>.
    /// </summary>
    Task<SiteBannerEntity?> LoadLast();

    /// <summary>
    /// Добавляет баннер в контекст. Сохранение — <see cref="IUnitOfWork.SaveChangesAsync"/> вызывающим.
    /// </summary>
    void Add(SiteBannerEntity banner);
}
