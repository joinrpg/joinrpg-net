using System.Net;
using System.Text;

namespace JoinRpg.Common.Telegram.Test;

internal sealed class TelegramBotApiTestHandler : HttpMessageHandler
{
    private readonly Func<TelegramBotApiRequest, CancellationToken, Task<HttpResponseMessage>> responseFactory;

    public TelegramBotApiTestHandler(HttpStatusCode statusCode, string json)
        : this((_, _) => Task.FromResult(CreateJsonResponse(statusCode, json)))
    {
    }

    public TelegramBotApiTestHandler(Exception exception)
        : this((_, _) => Task.FromException<HttpResponseMessage>(exception))
    {
    }

    public TelegramBotApiTestHandler(Func<CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : this((_, cancellationToken) => responseFactory(cancellationToken))
    {
    }

    public TelegramBotApiTestHandler(
        Func<TelegramBotApiRequest, CancellationToken, Task<HttpResponseMessage>> responseFactory)
    {
        this.responseFactory = responseFactory;
    }

    public List<TelegramBotApiRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken);
        var apiRequest = new TelegramBotApiRequest(request.Method, request.RequestUri, content);
        Requests.Add(apiRequest);

        return await responseFactory(apiRequest, cancellationToken);
    }

    public static HttpResponseMessage CreateJsonResponse(HttpStatusCode statusCode, string json)
        => new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
}

internal sealed record TelegramBotApiRequest(HttpMethod Method, Uri? RequestUri, string? Content);
