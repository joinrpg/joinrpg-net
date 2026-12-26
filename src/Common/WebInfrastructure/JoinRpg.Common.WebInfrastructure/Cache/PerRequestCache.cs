using System.Collections.Concurrent;

namespace JoinRpg.Common.WebInfrastructure.Cache;

/// <summary>
/// Кеш значений на время одного запроса (регистрируется как scoped).
/// </summary>
public class PerRequestCache<TKey, TValue>
    where TKey : notnull, IEquatable<TKey>
    where TValue : class
{
    private readonly ConcurrentDictionary<TKey, TValue> cache = new();

    /// <summary>
    /// Значение по ключу или <see langword="null"/>, если его нет.
    /// </summary>
    public TValue? TryGet(TKey key)
    {
        if (cache.TryGetValue(key, out var value))
        {
            return value;
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Записывает значение по ключу, перезаписывая существующее.
    /// </summary>
    public void Set(TKey key, TValue value)
    {
        _ = cache.AddOrUpdate(key, _ => value, (_, _) => value);
    }


}
