using System.Diagnostics;
using System.Net;
using System.Text;
using JoinRpg.IdPortal.OAuthServer.Cimd;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.Test.Cimd;

/// <summary>
/// Когда загрузчик идёт через прокси, а когда нет. Хост — публичный IP-литерал: проверка адреса
/// его пропускает и не обращается к DNS, а сами запросы до сети не доходят.
/// </summary>
public class CimdMetadataLoaderProxyTests
{
    private const string PublicUrl = "https://8.8.8.8/client.json";
    private const string ProxyPassword = "proxy-password";

    private static readonly CimdProxyOptions Proxy = new()
    {
        Address = $"http://address-user:{ProxyPassword}@proxy.example.com:8080",
        Username = "proxy-user",
        Password = ProxyPassword,
    };

    private readonly StubHandler direct = new();
    private readonly StubHandler viaProxy = new();
    private readonly ListLogger logger = new();

    [Theory]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task DirectNonSuccess_FallsBackToProxy(HttpStatusCode status)
    {
        direct.Respond = _ => Task.FromResult(Redirect(status));
        viaProxy.Respond = _ => Task.FromResult(Document());

        (await Load(Proxy)).ShouldNotBeNull().ClientName.ShouldBe("Test client");

        direct.Requests.ShouldBe(1);
        viaProxy.Requests.ShouldBe(1);
    }

    [Fact]
    public async Task DirectNetworkError_FallsBackToProxy()
    {
        direct.Respond = _ => throw new HttpRequestException("connection refused");
        viaProxy.Respond = _ => Task.FromResult(Document());

        (await Load(Proxy)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DirectTimeout_FallsBackToProxy()
    {
        direct.Respond = Hang;
        viaProxy.Respond = _ => Task.FromResult(Document());

        (await Load(Proxy, directTimeout: TimeSpan.FromMilliseconds(50))).ShouldNotBeNull();
    }

    [Fact]
    public async Task DirectHangsOnBody_FallsBackToProxy()
    {
        direct.Respond = _ => Task.FromResult(Json(new StreamContent(new HangingStream())));
        viaProxy.Respond = _ => Task.FromResult(Document());

        (await Load(Proxy, directTimeout: TimeSpan.FromMilliseconds(50))).ShouldNotBeNull();
    }

    [Fact]
    public async Task BothHang_ProxyGetsOnlyRemainderOfTotalBudget()
    {
        var proxyTime = TimeSpan.MaxValue;
        direct.Respond = Hang;
        viaProxy.Respond = async ct =>
        {
            var watch = Stopwatch.StartNew();
            try
            {
                return await Hang(ct);
            }
            finally
            {
                proxyTime = watch.Elapsed;
            }
        };

        (await Load(Proxy, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(2))).ShouldBeNull();

        // Прокси достаётся остаток, ~0,5 с. Без общего бюджета он получил бы все 2 с.
        proxyTime.ShouldBeLessThan(TimeSpan.FromSeconds(1.25));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not a uri")]
    public async Task WithoutUsableProxy_MakesSingleDirectRequest(string? address)
    {
        direct.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));

        (await Load(new CimdProxyOptions { Address = address })).ShouldBeNull();

        direct.Requests.ShouldBe(1);
        viaProxy.Requests.ShouldBe(0);
    }

    [Fact]
    public async Task BothFail_ResultIsNotCached()
    {
        direct.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));
        viaProxy.Respond = _ => throw new HttpRequestException("proxy is down");
        var loader = CreateLoader(Proxy);

        (await loader.LoadAsync(Parse(PublicUrl))).ShouldBeNull();
        (await loader.LoadAsync(Parse(PublicUrl))).ShouldBeNull();

        direct.Requests.ShouldBe(2);
        viaProxy.Requests.ShouldBe(2);
    }

    [Fact]
    public async Task DocumentFromProxy_IsCached()
    {
        direct.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));
        viaProxy.Respond = _ => Task.FromResult(Document());
        var loader = CreateLoader(Proxy);

        _ = (await loader.LoadAsync(Parse(PublicUrl))).ShouldNotBeNull();
        _ = (await loader.LoadAsync(Parse(PublicUrl))).ShouldNotBeNull();

        direct.Requests.ShouldBe(1);
        viaProxy.Requests.ShouldBe(1);
    }

    [Theory]
    [InlineData("https://127.0.0.1/client.json")]
    [InlineData("https://169.254.169.254/client.json")]
    public async Task ForbiddenAddress_MakesNoRequests(string url)
    {
        (await CreateLoader(Proxy).LoadAsync(Parse(url))).ShouldBeNull();

        direct.Requests.ShouldBe(0);
        viaProxy.Requests.ShouldBe(0);
    }

    [Fact]
    public async Task DirectSuccess_DoesNotUseProxy()
    {
        direct.Respond = _ => Task.FromResult(Document());

        (await Load(Proxy)).ShouldNotBeNull();

        viaProxy.Requests.ShouldBe(0);
    }

    [Fact]
    public async Task DirectInvalidDocument_DoesNotUseProxy()
    {
        direct.Respond = _ => Task.FromResult(Json(new StringContent("{}")));

        (await Load(Proxy)).ShouldBeNull();

        viaProxy.Requests.ShouldBe(0);
    }

    [Fact]
    public async Task CallerCancellation_DoesNotUseProxy()
    {
        using var cts = new CancellationTokenSource();
        direct.Respond = ct =>
        {
            cts.Cancel();
            return Hang(ct);
        };

        (await CreateLoader(Proxy).LoadAsync(Parse(PublicUrl), cts.Token)).ShouldBeNull();

        viaProxy.Requests.ShouldBe(0);
    }

    [Fact]
    public async Task ProxyRedirect_IsRejected()
    {
        direct.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));
        viaProxy.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));

        (await Load(Proxy)).ShouldBeNull();
    }

    [Fact]
    public async Task ProxyOversizedDocument_IsRejected()
    {
        direct.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));
        // Документ валиден, отличается только размером: пробелы в конце JSON допустимы.
        viaProxy.Respond = _ => Task.FromResult(
            Json(new StringContent(ValidJson + new string(' ', CimdMetadataLoader.MaxDocumentBytes))));

        (await Load(Proxy)).ShouldBeNull();
    }

    [Fact]
    public async Task Logs_NameRouteAndProxyWithoutPassword()
    {
        direct.Respond = _ => Task.FromResult(Redirect(HttpStatusCode.Found));
        viaProxy.Respond = _ => Task.FromResult(Document());

        _ = await Load(Proxy);

        var logs = string.Join('\n', logger.Messages);
        logs.ShouldContain("напрямую ответил 302 с редиректом на https://example.com/unavailable");
        logs.ShouldContain("получен через прокси http://proxy.example.com:8080");
        logs.ShouldNotContain(ProxyPassword);
    }

    private const string ValidJson = $$"""
        {"client_id":"{{PublicUrl}}","client_name":"Test client","redirect_uris":["http://127.0.0.1:3000/callback"]}
        """;

    private Task<CimdDocument?> Load(
        CimdProxyOptions proxy, TimeSpan? directTimeout = null, TimeSpan? totalTimeout = null)
        => CreateLoader(proxy, directTimeout, totalTimeout).LoadAsync(Parse(PublicUrl));

    private CimdMetadataLoader CreateLoader(
        CimdProxyOptions proxy, TimeSpan? directTimeout = null, TimeSpan? totalTimeout = null)
        => new(
            new StubClientFactory(direct, viaProxy),
            Options.Create(proxy),
            new MemoryCache(new MemoryCacheOptions()),
            logger)
        {
            DirectAttemptTimeout = directTimeout ?? CimdMetadataLoader.DirectWithFallbackTimeout,
            TotalTimeout = totalTimeout ?? CimdMetadataLoader.TotalWithFallbackTimeout,
        };

    private static CimdClientId Parse(string url)
    {
        CimdClientId.TryParse(url, out var clientId).ShouldBeTrue();
        return clientId!;
    }

    private static HttpResponseMessage Document() => Json(new StringContent(ValidJson));

    private static HttpResponseMessage Json(HttpContent content)
    {
        content.Headers.ContentType = new("application/json");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private static HttpResponseMessage Redirect(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent("", Encoding.UTF8) };
        response.Headers.Location = new Uri("https://example.com/unavailable");
        return response;
    }

    private static async Task<HttpResponseMessage> Hang(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException("Недостижимо");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } =
            _ => throw new InvalidOperationException("Запрос не ожидался");

        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            return Respond(ct);
        }
    }

    private sealed class StubClientFactory(StubHandler direct, StubHandler viaProxy) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            var handler = name switch
            {
                CimdMetadataLoader.DirectClientName => direct,
                CimdMetadataLoader.ProxyClientName => viaProxy,
                _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
            };
            var client = new HttpClient(handler, disposeHandler: false);
            CimdMetadataLoader.ConfigureHttpClient(client);
            return client;
        }
    }

    /// <summary>Заголовки пришли, а тело — никогда.</summary>
    private sealed class HangingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class ListLogger : ILogger<CimdMetadataLoader>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Messages.Add($"{formatter(state, exception)} {exception}");
    }
}
