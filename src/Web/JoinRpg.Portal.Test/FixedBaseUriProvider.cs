using JoinRpg.Web.UriLocators;

namespace JoinRpg.Portal.Test;

/// <summary>Базовый адрес для <see cref="UriLocator"/> в юнит-тестах без контейнера портала.</summary>
internal sealed class FixedBaseUriProvider(string baseUri) : IBaseUriProvider
{
    public Uri BaseUri { get; } = new(baseUri);

    public static UriLocator Locator(string baseUri = "https://example.com/") => new(new FixedBaseUriProvider(baseUri));
}
