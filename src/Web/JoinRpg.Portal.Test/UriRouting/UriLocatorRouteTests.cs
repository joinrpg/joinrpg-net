using System.Linq.Expressions;
using System.Reflection;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.Web.UriLocators;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>
/// Ссылки общего <see cref="UriLocator"/> проверяются настоящим роутингом портала: URL должен
/// однозначно попадать в нужный action или страницу с нужными значениями, а фрагмент — совпадать
/// с ожидаемым (ADR032).
/// </summary>
/// <remarks>
/// <para>
/// Локатор берётся из контейнера портала — так заодно проверяется, что интерфейс зарегистрирован
/// и резолвится именно в <see cref="UriLocator"/>.
/// </para>
/// <para>
/// Случаи разложены partial-файлами по областям (<c>UriLocatorRouteTests.Plots.cs</c> и т. п.) —
/// полями типа <see cref="LocatorCase"/>[]; общий список собирается рефлексией по всем таким полям.
/// </para>
/// </remarks>
public partial class UriLocatorRouteTests(RouteProbeFixture fixture) : IClassFixture<RouteProbeFixture>
{
    /// <summary>
    /// Случаи, про которые известно, что ссылка неверна, с причиной. Чинятся в следующих PR ADR032.
    /// </summary>
    private static readonly Dictionary<string, string> KnownDiscrepancies = [];

    // Лениво: поля со случаями лежат в других partial-файлах, порядок их инициализации не определён.
    private static readonly Lazy<LocatorCase[]> AllCasesLazy = new(() =>
        [.. typeof(UriLocatorRouteTests)
            .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(field => field.FieldType == typeof(LocatorCase[]))
            .SelectMany(field => (LocatorCase[])field.GetValue(null)!)]);

    private static LocatorCase[] AllCases => AllCasesLazy.Value;

    public static TheoryData<string> CaseNames() => [.. AllCases.Select(c => c.Name)];

    public static TheoryData<Type> LocatorInterfaces() => [.. UriLocatorRegistration.LocatorInterfaces];

    [SkippableTheory]
    [MemberData(nameof(CaseNames))]
    public async Task LocatorUriShouldResolveToExpectedEndpoint(string caseName)
    {
        Skip.If(KnownDiscrepancies.TryGetValue(caseName, out var reason), reason);

        var @case = AllCases.Single(c => c.Name == caseName);
        var uri = @case.Invoke(fixture.ServerServices.GetRequiredService(@case.LocatorType));

        uri.IsAbsoluteUri.ShouldBeTrue();
        var outcome = await fixture.ProbeAsync(uri, @case.HttpMethod);

        outcome.ShouldResolveTo(@case.Expected, @case.Values);
        uri.ShouldHaveFragment(@case.Fragment);
    }

    [Fact]
    public void EveryMethodOfLocatorInterfacesShouldHaveCase()
    {
        var covered = AllCases.Select(c => c.LocatorMethod).ToHashSet();

        var locatorInterfaces = typeof(UriLocator).GetInterfaces().Where(IsUriLocatorInterface).ToList();
        var missing = locatorInterfaces
            .SelectMany(type => type.GetMethods())
            .Where(method => !covered.Contains(method))
            .Select(method => $"{TypeName(method.DeclaringType!)}.{method.Name}")
            .ToList();

        locatorInterfaces.ShouldNotBeEmpty();
        missing.ShouldBeEmpty();
    }

    /// <summary>
    /// <c>UriServiceImpl</c> регистрируется в Autofac после <c>AddUriLocator()</c>: оставленный у него
    /// интерфейс молча перекрыл бы общий локатор.
    /// </summary>
    [Theory]
    [MemberData(nameof(LocatorInterfaces))]
    public void PortalContainerShouldResolveLocatorInterfaceToUriLocator(Type locatorInterface)
        => fixture.ServerServices.GetRequiredService(locatorInterface).ShouldBeOfType<UriLocator>();

    [Fact]
    public void CaseNamesShouldBeUnique()
    {
        var duplicates = AllCases
            .GroupBy(c => c.Name)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        duplicates.ShouldBeEmpty();
    }

    [Fact]
    public void KnownDiscrepanciesShouldReferToExistingCases()
    {
        var names = AllCases.Select(c => c.Name).ToHashSet();

        KnownDiscrepancies.Keys.Where(key => !names.Contains(key)).ShouldBeEmpty();
    }

    private static bool IsUriLocatorInterface(Type type)
        => (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IUriLocator<>))
            || type.Name.EndsWith("UriLocator", StringComparison.Ordinal);

    /// <param name="call">Вызов метода локатора — по нему же считается покрытие.</param>
    /// <param name="values">Ожидаемые значения из пути и query; <c>null</c> у свойства — значения быть не должно.</param>
    /// <param name="variant">Уточнение имени случая, если у метода их несколько.</param>
    /// <param name="fragment">Ожидаемый фрагмент вместе с <c>#</c>; роутинг его не видит.</param>
    private static LocatorCase Case<TLocator>(
        Expression<Func<TLocator, Uri>> call,
        ExpectedEndpoint expected,
        object? values = null,
        string? variant = null,
        string fragment = "",
        HttpMethod? method = null)
        where TLocator : class
    {
        var methodInfo = ((MethodCallExpression)call.Body).Method;
        var compiled = call.Compile();
        var name = $"{TypeName(typeof(TLocator))}.{methodInfo.Name}" + (variant is null ? "" : $" ({variant})");
        return new LocatorCase(
            name,
            typeof(TLocator),
            methodInfo,
            locator => compiled((TLocator)locator),
            expected,
            values,
            fragment,
            method ?? HttpMethod.Get);
    }

    private static string TypeName(Type type)
        => type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>"
            : type.Name;

    private sealed record LocatorCase(
        string Name,
        Type LocatorType,
        MethodInfo LocatorMethod,
        Func<object, Uri> Invoke,
        ExpectedEndpoint Expected,
        object? Values,
        string Fragment,
        HttpMethod HttpMethod);
}

/// <summary>Общие для всех областей идентификаторы — отдельным классом, чтобы не зависеть от порядка инициализации partial-файлов.</summary>
internal static class LocatorTestIds
{
    public static readonly ProjectIdentification ProjectId = new(1620);
    public static readonly CharacterIdentification CharId = new(ProjectId, 999);
    public static readonly CharacterGroupIdentification GroupId = new(ProjectId, 43014);
}
