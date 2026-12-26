using System.Collections.Concurrent;

namespace JoinRpg.Common.WebInfrastructure.Cache;

/// <summary>
/// Кеш значений на всё время жизни приложения (регистрируется как singleton).
/// </summary>
public class SingletonCache<TKey, TValue>
    where TKey : notnull, IEquatable<TKey>
    where TValue : class
{
    private readonly ConcurrentDictionary<TKey, TValue> cache = new();

    /// <summary>
    /// Значение по ключу или <see langword="null"/>, если его нет.
    /// </summary>
    public TValue? TryGet(TKey key) => cache.TryGetValue(key, out var value) ? value : null;

    /// <summary>
    /// Записывает значение по ключу, перезаписывая существующее.
    /// </summary>
    public void Set(TKey key, TValue value) => _ = cache.AddOrUpdate(key, _ => value, (_, _) => value);

    /// <summary>
    /// Возвращает значение по ключу; если его нет, создаёт через <paramref name="fabric"/> и сохраняет.
    /// </summary>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> fabric) => cache.GetOrAdd(key, fabric);

    /// <summary>
    /// Заменяет значение, только если сейчас там лежит именно <paramref name="comparisonValue"/>.
    /// </summary>
    public bool TryUpdate(TKey key, TValue newValue, TValue comparisonValue) => cache.TryUpdate(key, newValue, comparisonValue);
}
