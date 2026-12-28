using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Web.ProjectMasterTools.Finance;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.UriLocators.Test;

/// <summary>
/// Регистрация и общие свойства <see cref="UriLocator"/>. Куда ведёт каждая ссылка, проверяет тест
/// маршрутов (<c>UriLocatorRouteTests</c> в <c>JoinRpg.Portal.Test</c>).
/// </summary>
public sealed class UriLocatorTest : IDisposable
{
    private static readonly ProjectIdentification ProjectId = new(1620);

    private readonly MutableBaseUriProvider _baseUri = new() { BaseUri = new Uri("https://joinrpg.ru/") };
    private readonly ServiceProvider _services;

    public UriLocatorTest()
        => _services = new ServiceCollection()
            .AddSingleton<IBaseUriProvider>(_baseUri)
            .AddUriLocator()
            .BuildServiceProvider();

    public static TheoryData<Type> LocatorInterfaces() => [.. UriLocatorRegistration.LocatorInterfaces];

    [Theory]
    [MemberData(nameof(LocatorInterfaces))]
    public void EveryLocatorInterfaceResolvesToSameInstance(Type locatorInterface)
        => _services.GetRequiredService(locatorInterface).ShouldBeSameAs(_services.GetRequiredService<UriLocator>());

    // Был пропущен в ручном списке регистраций клиента.
    [Fact]
    public void CharacterLocatorShouldResolve()
        => _services.GetService<IUriLocator<CharacterIdentification>>().ShouldNotBeNull();

    public static TheoryData<Type> ProjectEntityIds() => [.. typeof(IProjectEntityId).Assembly.GetExportedTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IProjectEntityId)))];

    /// <summary>Общий локатор обязан знать каждый тип id и отдавать ту же ссылку, что и локатор этого типа (ADR036 §7).</summary>
    [Theory]
    [MemberData(nameof(ProjectEntityIds))]
    public void CommonLocatorShouldGiveSameLinkAsTypedOne(Type idType)
    {
        var id = CreateId(idType);
        var typedLocator = typeof(IUriLocator<>).MakeGenericType(idType);
        var expected = typedLocator.GetMethod(nameof(IUriLocator<>.GetUri))!.Invoke(_services.GetRequiredService(typedLocator), [id]);

        Locator<IUriLocator<IProjectEntityId>>().GetUri(id).ShouldBe(expected);
    }

    /// <summary>Чисел в id от одного до четырёх, и строка с неподходящим их количеством не разбирается.</summary>
    private static IProjectEntityId CreateId(Type idType)
    {
        foreach (var numbers in (string[])["1", "1-2", "1-2-3", "1-2-3-4"])
        {
            if (ProjectEntityIdParser.TryParseId($"{idType.Name}({numbers})", out var id) && id.GetType() == idType)
            {
                return id;
            }
        }

        throw new InvalidOperationException($"ProjectEntityIdParser не знает {idType.Name}");
    }

    [Fact]
    public void LinksAreAbsoluteFromBaseUri()
        => Locator<IUriLocator<ProjectIdentification>>().GetUri(ProjectId).AbsoluteUri.ShouldBe("https://joinrpg.ru/1620/home");

    // Локатор — singleton, а на сервере базовый адрес зависит от запроса: читать его надо на каждый вызов.
    [Fact]
    public void BaseUriIsReadOnEveryCall()
    {
        var locator = Locator<IUriLocator<ProjectIdentification>>();
        _ = locator.GetUri(ProjectId);

        _baseUri.BaseUri = new Uri("http://localhost:5001/");

        locator.GetUri(ProjectId).AbsoluteUri.ShouldBe("http://localhost:5001/1620/home");
    }

    [Fact]
    public void StringValuesAreEscaped()
        => Locator<IFinanceSettingsUriLocator>().GetMasterSummaryExportUri(ProjectId, "a b&c=d#e").Query.ShouldBe("?token=a%20b%26c%3Dd%23e");

    private T Locator<T>() where T : notnull => _services.GetRequiredService<T>();

    public void Dispose() => _services.Dispose();

    private sealed class MutableBaseUriProvider : IBaseUriProvider
    {
        public required Uri BaseUri { get; set; }
    }
}
