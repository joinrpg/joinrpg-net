namespace JoinRpg.Portal.Infrastructure;

/// <summary>
/// Обход бага Firefox со сжатой статикой, https://bugzilla.mozilla.org/show_bug.cgi?id=2110479
/// Можно убрать, когда исправят его или https://github.com/dotnet/aspnetcore/issues/71357
/// </summary>
public static class StaticAssetsRangeExtensions
{
    /// <summary>
    /// Убирает <c>Accept-Ranges</c> у ответов с <c>Content-Encoding</c>. Если уйти со страницы посреди загрузки,
    /// Firefox из-за этого заголовка оставляет в кеше обрезанный файл, но докачивать сжатое не умеет и потом
    /// скачивает его целиком при каждом открытии страницы — так перекачивались мегабайты WASM.
    /// Без заголовка он выбрасывает обрезок и со следующей загрузки берёт файл из кеша.
    /// </summary>
    /// <remarks>
    /// Именно убираем, а не ставим <c>none</c>: на запросы с <c>Range</c> сервер отвечает как раньше.
    /// Обычный middleware здесь не годится: эндпоинты статики с <c>ShortCircuit()</c> выполняются до него.
    /// </remarks>
    public static TBuilder WithoutAcceptRangesForCompressed<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint =>
        {
            if (endpoint.RequestDelegate is not { } next)
            {
                return;
            }
            endpoint.RequestDelegate = context =>
            {
                context.Response.OnStarting(RemoveAcceptRanges, context.Response);
                return next(context);
            };
        });
        return builder;
    }

    private static Task RemoveAcceptRanges(object state)
    {
        var headers = ((HttpResponse)state).Headers;
        if (headers.ContentEncoding.Count > 0)
        {
            headers.AcceptRanges = default;
        }
        return Task.CompletedTask;
    }
}
