using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Test;

public class RequestBaseUriProviderTest
{
    private readonly HttpContextAccessor _accessor = new();

    private RequestBaseUriProvider Provider => new(
        _accessor,
        Options.Create(new NotificationsOptions { ServiceAccountEmail = "support@joinrpg.ru" }));

    [Fact]
    public void InsideRequestUsesRequestHost()
    {
        _accessor.HttpContext = Request("http", "localhost:5001");

        Provider.BaseUri.AbsoluteUri.ShouldBe("http://localhost:5001/");
    }

    // Фоновые джобы и рассылки: запроса нет — домен из настроек уведомлений.
    [Fact]
    public void OutsideRequestUsesNotificationsBaseDomain()
        => Provider.BaseUri.AbsoluteUri.ShouldBe("https://joinrpg.ru/");

    // Провайдер живёт в singleton-локаторе — закешированный адрес зафиксировался бы по первому вызову.
    [Fact]
    public void BaseUriIsComputedOnEveryCall()
    {
        var provider = Provider;
        _ = provider.BaseUri;

        _accessor.HttpContext = Request("https", "dev.joinrpg.ru");
        provider.BaseUri.AbsoluteUri.ShouldBe("https://dev.joinrpg.ru/");

        _accessor.HttpContext = null;
        provider.BaseUri.AbsoluteUri.ShouldBe("https://joinrpg.ru/");
    }

    private static DefaultHttpContext Request(string scheme, string host)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        return context;
    }
}
