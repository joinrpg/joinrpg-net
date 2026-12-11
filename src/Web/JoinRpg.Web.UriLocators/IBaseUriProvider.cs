namespace JoinRpg.Web.UriLocators;

/// <summary>
/// Базовый адрес сайта, от которого <see cref="UriLocator"/> строит абсолютные ссылки (ADR032).
/// </summary>
/// <remarks>
/// Реализацию регистрирует хост: портал — хост текущего запроса (вне запроса — домен из настроек),
/// WASM-клиент — <c>NavigationManager.BaseUri</c>. Локатор — singleton и читает адрес на каждый вызов,
/// поэтому реализация не должна кешировать значение, если оно зависит от запроса.
/// </remarks>
public interface IBaseUriProvider
{
    /// <summary>Абсолютный адрес корня сайта.</summary>
    Uri BaseUri { get; }
}
