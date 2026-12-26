namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Строит абсолютную ссылку на объект типа <typeparamref name="T"/>.</summary>
public interface IUriLocator<T>
{
    /// <summary>Возвращает ссылку, по которой доступен <paramref name="target"/>.</summary>
    Uri GetUri(T target);
}
