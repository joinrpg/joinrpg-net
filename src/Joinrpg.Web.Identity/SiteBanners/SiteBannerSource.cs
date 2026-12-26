using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Joinrpg.Web.Identity.SiteBanners;

/// <summary>
/// Последний баннер сайта для показа на страницах (ADR034): читается на каждой странице, поэтому кешируется на минуту.
/// </summary>
/// <remarks>
/// Репозиторий берётся из отдельного scope: layout рендерится одновременно со страницей, а общий с ней DbContext
/// двух запросов сразу не выдерживает.
/// </remarks>
public class SiteBannerSource(IServiceScopeFactory scopeFactory, IMemoryCache cache, ILogger<SiteBannerSource> logger)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);
    private static readonly object CacheKey = new();

    /// <summary>
    /// Последний баннер, в том числе снятый. <c>null</c> — баннеров не было или прочитать не удалось: страница
    /// (среди них и страница ошибки) не должна падать из-за баннера.
    /// </summary>
    public async Task<SiteBannerInfo?> GetLast()
    {
        if (cache.TryGetValue(CacheKey, out SiteBannerInfo? cached))
        {
            return cached;
        }

        try
        {
            return await Reload();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось прочитать баннер сайта");
            // Сбой тоже запоминаем: иначе при недоступной базе каждая страница ждала бы таймаута.
            // Но соседний запрос мог за это время прочитать баннер — его не затираем
            return cache.TryGetValue(CacheKey, out cached) ? cached : cache.Set<SiteBannerInfo?>(CacheKey, null, CacheDuration);
        }
    }

    /// <summary>
    /// Читает последний баннер мимо кеша и обновляет кеш. Сбой чтения не скрывает.
    /// </summary>
    public async Task<SiteBannerInfo?> Reload()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var banner = await scope.ServiceProvider.GetRequiredService<ISiteBannerRepository>().GetLast();
        return cache.Set(CacheKey, banner, CacheDuration);
    }
}
