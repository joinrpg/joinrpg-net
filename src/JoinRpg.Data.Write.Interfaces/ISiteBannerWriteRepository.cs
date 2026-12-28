using JoinRpg.DataModel;

namespace JoinRpg.Data.Write.Interfaces;

public interface ISiteBannerWriteRepository
{
    /// <summary>
    /// Последний баннер аудитории, в том числе снятый. Изменения сохраняет <see cref="IUnitOfWork.SaveChangesAsync"/>.
    /// </summary>
    Task<SiteBannerEntity?> LoadLast(bool mastersOnly);

    /// <summary>
    /// Добавляет баннер в контекст. Сохранение — <see cref="IUnitOfWork.SaveChangesAsync"/> вызывающим.
    /// </summary>
    void Add(SiteBannerEntity banner);
}
