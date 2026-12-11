using JoinRpg.Web.UriLocators;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Blazor.Client;

/// <summary>
/// Базовый адрес ссылок в WASM — <see cref="NavigationManager.BaseUri"/>; в WASM он singleton.
/// </summary>
internal sealed class NavigationManagerBaseUriProvider(NavigationManager navigationManager) : IBaseUriProvider
{
    public Uri BaseUri => new(navigationManager.BaseUri);
}
