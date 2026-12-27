using System.Security.Claims;
using JoinRpg.Portal.Pages.GamePages;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test.Pages;

/// <summary>
/// Номер страницы грида из адреса доходит до страницы (#6858). Запрос идёт через настоящий роутинг:
/// <c>page</c> — служебное значение роута Razor Pages, и без него конфликт имён не воспроизводится.
/// </summary>
public class ClaimsGridPageNumberBindingTest(ClaimsGridPageNumberBindingTest.Fixture fixture)
    : IClassFixture<ClaimsGridPageNumberBindingTest.Fixture>
{
    [Theory]
    [InlineData("/1/claims?page=3", "3")]
    [InlineData("/1/claims?Page=3&status=Active", "3")]
    [InlineData("/1/claims", "null")]
    [InlineData("/1/claims?page=abc", "null")]
    [InlineData("/1/captain?page=3", "3")]
    [InlineData("/1/captain", "null")]
    [InlineData("/1/captain?page=abc", "null")]
    public async Task PageNumber_ComesFromQueryString(string url, string expected)
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync(url);

        (await response.Content.ReadAsStringAsync()).ShouldBe(expected);
    }

    public sealed class Fixture : IDisposable
    {
        private readonly IntegrationTestPortalFactory baseFactory = new();
        private readonly WebApplicationFactory<Program> factory;

        public Fixture() => factory = baseFactory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(services =>
            {
                _ = services.AddSingleton<IPolicyEvaluator, AllowAllPolicyEvaluator>();
                _ = services.Configure<MvcOptions>(options => options.Filters.Add(new ReturnPageNumberFilter()));
            }));

        public HttpClient CreateClient() => factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        public void Dispose()
        {
            factory.Dispose();
            baseFactory.Dispose();
        }
    }

    /// <summary>Вместо обработчика страницы отдаёт связанный номер — рендер и база не нужны.</summary>
    private sealed class ReturnPageNumberFilter : IPageFilter, IOrderedFilter
    {
        public int Order => int.MinValue;

        public void OnPageHandlerSelected(PageHandlerSelectedContext context) { }

        public void OnPageHandlerExecuting(PageHandlerExecutingContext context)
        {
            var pageNumber = context.HandlerInstance switch
            {
                ClaimsModel claims => claims.PageNumber,
                CaptainCabinetModel captain => captain.PageNumber,
                var other => throw new InvalidOperationException($"Неожиданная страница {other.GetType()}"),
            };
            context.Result = new ContentResult { Content = pageNumber?.ToString() ?? "null" };
        }

        public void OnPageHandlerExecuted(PageHandlerExecutedContext context) { }
    }

    /// <summary>Права проверяются по базе, а тест не о них.</summary>
    private sealed class AllowAllPolicyEvaluator : IPolicyEvaluator
    {
        public Task<AuthenticateResult> AuthenticateAsync(AuthorizationPolicy policy, HttpContext context)
            => Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(), "Test")));

        public Task<PolicyAuthorizationResult> AuthorizeAsync(
            AuthorizationPolicy policy, AuthenticateResult authenticationResult, HttpContext context, object? resource)
            => Task.FromResult(PolicyAuthorizationResult.Success());
    }
}
