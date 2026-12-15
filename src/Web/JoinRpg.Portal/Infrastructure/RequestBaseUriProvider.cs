using JoinRpg.Interfaces;
using JoinRpg.Web.UriLocators;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Infrastructure;

/// <summary>
/// Базовый адрес ссылок на сервере: схема и хост текущего запроса, вне запроса (фоновые джобы,
/// рассылки) — <see cref="NotificationsOptions.BaseDomain"/>.
/// </summary>
/// <remarks>
/// Вычисляется на каждый вызов и не кешируется: локатор — singleton, и закешированный адрес
/// зафиксировался бы по первому запросу (или по настройкам, если первым была джоба).
/// </remarks>
internal sealed class RequestBaseUriProvider(
    IHttpContextAccessor httpContextAccessor,
    IOptions<NotificationsOptions> notificationOptions) : IBaseUriProvider
{
    public Uri BaseUri
        => httpContextAccessor.HttpContext?.Request is { } request
            ? new Uri($"{request.Scheme}://{request.Host}")
            : notificationOptions.Value.BaseDomain;
}
