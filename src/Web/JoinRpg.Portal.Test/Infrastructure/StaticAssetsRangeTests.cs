using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using JoinRpg.Portal.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace JoinRpg.Portal.Test.Infrastructure;

/// <summary>
/// У сжатой статики нет Accept-Ranges (баг Firefox 2110479: обрезанный при обрыве файл перекачивается вечно),
/// у несжатой он остаётся, а запросы с Range работают в обоих случаях.
/// </summary>
public sealed class StaticAssetsRangeTests : IAsyncLifetime
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("static-assets-range");
    private WebApplication app = null!;

    public async Task InitializeAsync()
    {
        var content = Enumerable.Range(0, 1000).Select(i => (byte)i).ToArray();
        var webRoot = root.CreateSubdirectory("wwwroot").FullName;
        await File.WriteAllBytesAsync(Path.Combine(webRoot, "app.wasm"), content);
        var gzPath = Path.Combine(webRoot, "app.wasm.gz");
        await using (var gz = new GZipStream(File.Create(gzPath), CompressionLevel.Fastest))
        {
            await gz.WriteAsync(content);
        }

        var manifest = Path.Combine(root.FullName, "test.staticwebassets.endpoints.json");
        await File.WriteAllTextAsync(manifest, $$"""
            {
              "Version": 1,
              "ManifestType": "Publish",
              "Endpoints": [
                {{Endpoint("app.wasm", content.Length, "plain", selectors: "", extraHeaders: "")}},
                {{Endpoint("app.wasm.gz", new FileInfo(gzPath).Length, "gz",
                    selectors: """{ "Name": "Content-Encoding", "Value": "gzip", "Quality": "1.0" }""",
                    extraHeaders: """, { "Name": "Content-Encoding", "Value": "gzip" }""")}}
              ]
            }
            """);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = root.FullName,
            WebRootPath = webRoot,
            EnvironmentName = "Production",
        });
        _ = builder.WebHost.UseTestServer();
        app = builder.Build();
        // Как в Startup: ShortCircuit выполняет эндпоинт до остальных middleware.
        _ = app.MapStaticAssets(manifest).WithoutAcceptRangesForCompressed().ShortCircuit();
        await app.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await app.DisposeAsync();
        root.Delete(recursive: true);
    }

    [Fact]
    public async Task Compressed_NoAcceptRanges()
    {
        var response = await Send(gzip: true);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.ShouldBe(["gzip"]);
        response.Headers.AcceptRanges.ShouldBeEmpty();
    }

    [Fact]
    public async Task Uncompressed_KeepsAcceptRanges()
    {
        var response = await Send(gzip: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.ShouldBeEmpty();
        response.Headers.AcceptRanges.ShouldBe(["bytes"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RangeRequest_StillPartialContent(bool gzip)
    {
        var response = await Send(gzip, new RangeHeaderValue(10, 19));

        response.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await response.Content.ReadAsByteArrayAsync()).Length.ShouldBe(10);
    }

    /// <summary>Заголовками из 304 браузер обновляет запись в кеше, поэтому Accept-Ranges не должно быть и там.</summary>
    [Fact]
    public async Task CompressedNotModified_NoAcceptRanges()
    {
        var response = await Send(gzip: true, etag: "\"gz\"");

        response.StatusCode.ShouldBe(HttpStatusCode.NotModified);
        response.Headers.AcceptRanges.ShouldBeEmpty();
    }

    private Task<HttpResponseMessage> Send(bool gzip, RangeHeaderValue? range = null, string? etag = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/app.wasm");
        if (gzip)
        {
            request.Headers.AcceptEncoding.ParseAdd("gzip");
        }
        request.Headers.Range = range;
        if (etag is not null)
        {
            request.Headers.IfNoneMatch.ParseAdd(etag);
        }
        return app.GetTestClient().SendAsync(request);
    }

    private static string Endpoint(string assetFile, long length, string etag, string selectors, string extraHeaders) => $$"""
        {
          "Route": "app.wasm",
          "AssetFile": "{{assetFile}}",
          "Selectors": [{{selectors}}],
          "ResponseHeaders": [
            { "Name": "Content-Type", "Value": "application/wasm" },
            { "Name": "Content-Length", "Value": "{{length}}" },
            { "Name": "ETag", "Value": "\"{{etag}}\"" },
            { "Name": "Last-Modified", "Value": "Sat, 26 Dec 2026 09:13:24 GMT" },
            { "Name": "Vary", "Value": "Accept-Encoding" }{{extraHeaders}}
          ],
          "EndpointProperties": []
        }
        """;
}
