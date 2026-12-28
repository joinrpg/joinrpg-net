using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes.SiteBanners;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Web.Identity.SiteBanners;

/// <summary>
/// Последние баннеры сайта для показа на страницах (ADR034): читаются на каждой странице, поэтому кешируются на минуту.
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
    /// Последний баннер каждой аудитории, в том числе снятый. Если прочитать не удалось — баннеров нет: страница
    /// (среди них и страница ошибки) не должна падать из-за баннера.
    /// </summary>
    public async Task<LastSiteBanners> GetLast()
    {
        if (cache.TryGetValue(CacheKey, out LastSiteBanners? cached) && cached is not null)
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
            return cache.TryGetValue(CacheKey, out cached) && cached is not null
                ? cached
                : cache.Set(CacheKey, LastSiteBanners.None, CacheDuration);
        }
    }

    /// <summary>
    /// Читает последние баннеры мимо кеша и обновляет кеш. Сбой чтения не скрывает.
    /// </summary>
    public async Task<LastSiteBanners> Reload()
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var banners = await scope.ServiceProvider.GetRequiredService<ISiteBannerRepository>().GetLast();
        return cache.Set(CacheKey, banners, CacheDuration);
    }
}
