using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

/// <summary>
/// <see cref="UriLocatorExtensions.AddUriLocator"/> регистрирует локатор по всем интерфейсам-локаторам.
/// Что зарегистрирован каждый интерфейс, проверяет и тест покрытия в <c>UriLocatorRouteTests</c>:
/// он резолвит локатор для каждого случая.
/// </summary>
public sealed class UriLocatorRegistrationTest : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddUriLocator().BuildServiceProvider();

    // Был пропущен в ручном списке регистраций.
    [Fact]
    public void CharacterLocatorShouldResolve()
        => _services.GetService<IUriLocator<CharacterIdentification>>().ShouldNotBeNull();

    public void Dispose() => _services.Dispose();
}
