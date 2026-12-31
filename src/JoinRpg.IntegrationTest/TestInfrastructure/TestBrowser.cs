using System.Net;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;

namespace JoinRpg.IntegrationTest.TestInfrastructure;

/// <summary>
/// Браузер, который ходит по нескольким приложениям в одном процессе: хост адреса выбирает, чей <see cref="TestServer"/>
/// ответит. Cookie хранит по хостам, редиректы проходит сам и запоминает пройденные адреса.
/// </summary>
/// <remarks>SameSite не поддерживает: cookie уходят и с POST чужого сайта.</remarks>
public sealed class TestBrowser
{
    private const int MaxRedirects = 15;

    private readonly CookieContainer cookies = new();
    private readonly HostRouter router = new();
    private readonly HttpClient client;

    public TestBrowser() => client = new HttpClient(new CookieContainerHandler(cookies) { InnerHandler = router });

    /// <summary>Все запрошенные адреса по порядку, включая редиректы.</summary>
    public List<Uri> Visited { get; } = [];

    /// <summary>Вызывается перед каждым запросом: можно, например, забыть cookie.</summary>
    public Action<Uri>? BeforeRequest { get; set; }

    /// <summary>Назначает приложение хосту. Повторный вызов подменяет его, cookie остаются — как при выкатке новой версии.</summary>
    public void Route(string host, TestServer server) => router.Route(host, server);

    /// <summary>Открывает страницу и проходит по всем редиректам.</summary>
    public async Task<HttpResponseMessage> OpenAsync(string url)
        => await FollowRedirectsAsync(await SendAsync(new HttpRequestMessage(HttpMethod.Get, url)));

    /// <summary>Один запрос, без редиректов.</summary>
    public Task<HttpResponseMessage> GetWithoutRedirectsAsync(string url) => SendAsync(new HttpRequestMessage(HttpMethod.Get, url));

    /// <summary>Отправляет форму страницы, как это сделал бы браузер, и проходит по редиректам.</summary>
    /// <param name="page">Страница с формой.</param>
    /// <param name="formXPath">Какую форму отправить.</param>
    /// <param name="values">Значения, которые ввёл пользователь, и нажатая кнопка.</param>
    public async Task<HttpResponseMessage> SubmitAsync(
        HttpResponseMessage page, string formXPath, params (string Name, string Value)[] values)
    {
        var form = (await page.AsHtmlDocument()).DocumentNode.SelectSingleNode(formXPath)
            .ShouldNotBeNull($"На странице {GetUri(page)} нет формы {formXPath}");
        form.GetAttributeValue("method", "").ToLowerInvariant().ShouldBe("post");

        var fields = (form.SelectNodes(".//input[@name]") ?? Enumerable.Empty<HtmlNode>())
            .Where(input => input.GetAttributeValue("type", "") is not ("submit" or "checkbox"))
            .GroupBy(input => input.GetAttributeValue("name", ""))
            .ToDictionary(group => group.Key, group => WebUtility.HtmlDecode(group.First().GetAttributeValue("value", "")));
        foreach (var (name, value) in values)
        {
            form.SelectSingleNode($".//*[@name='{name}']").ShouldNotBeNull($"В форме {formXPath} нет поля {name}");
            fields[name] = value;
        }

        var action = WebUtility.HtmlDecode(form.GetAttributeValue("action", ""));
        return await PostAsync(new Uri(GetUri(page), action).ToString(), fields);
    }

    public async Task<HttpResponseMessage> PostAsync(string url, Dictionary<string, string> fields)
        => await FollowRedirectsAsync(await SendAsync(
            new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(fields) }));

    /// <summary>Cookie, которые ушли бы с запросом на этот адрес.</summary>
    public IEnumerable<Cookie> GetCookies(string url) => cookies.GetCookies(new Uri(url));

    /// <summary>Забывает cookie, как если бы они истекли или страницу открыли в другом браузере.</summary>
    public void ForgetCookies(string url, string namePrefix)
    {
        foreach (var cookie in GetCookies(url).Where(cookie => cookie.Name.StartsWith(namePrefix, StringComparison.Ordinal)))
        {
            cookie.Expired = true;
        }
    }

    public static Uri GetUri(HttpResponseMessage response) => response.RequestMessage.ShouldNotBeNull().RequestUri.ShouldNotBeNull();

    private async Task<HttpResponseMessage> FollowRedirectsAsync(HttpResponseMessage response)
    {
        for (var i = 0; i < MaxRedirects; i++)
        {
            if (response.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.MovedPermanently or HttpStatusCode.SeeOther))
            {
                return response;
            }
            var location = new Uri(GetUri(response), response.Headers.Location.ShouldNotBeNull());
            response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, location));
        }
        throw new InvalidOperationException(
            $"Редиректы зациклились: {string.Join(" -> ", Visited.TakeLast(MaxRedirects).Select(uri => uri.GetLeftPart(UriPartial.Path)))}");
    }

    private Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        var uri = request.RequestUri.ShouldNotBeNull();
        BeforeRequest?.Invoke(uri);
        Visited.Add(uri);
        return client.SendAsync(request);
    }

    private sealed class HostRouter : HttpMessageHandler
    {
        private readonly Dictionary<string, HttpMessageInvoker> servers = [];

        public void Route(string host, TestServer server) => servers[host] = new HttpMessageInvoker(server.CreateHandler());

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => servers.TryGetValue(request.RequestUri!.Host, out var server)
                ? server.SendAsync(request, cancellationToken)
                : throw new InvalidOperationException($"Браузер ушёл на чужой адрес {request.RequestUri}");
    }
}
