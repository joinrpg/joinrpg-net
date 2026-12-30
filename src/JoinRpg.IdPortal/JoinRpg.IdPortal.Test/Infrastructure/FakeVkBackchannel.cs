using System.Net;
using System.Text;

namespace JoinRpg.IdPortal.Test.Infrastructure;

/// <summary>
/// Серверные ответы ВК. Как именно сломаться, решает код авторизации, с которым тест вернулся «от ВК».
/// </summary>
public sealed class FakeVkBackchannel : HttpMessageHandler
{
    /// <summary>Обмен кода на токен не дошёл до ВК.</summary>
    public const string TokenThrows = "token-throws";

    /// <summary>ВК ответил на обмен кода ошибкой 503.</summary>
    public const string TokenUnavailable = "token-503";

    /// <summary>Токен выдан, но запрос профиля отвечает ошибкой 503.</summary>
    public const string ProfileUnavailable = "profile-503";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);

        if (body.Contains(TokenThrows))
        {
            throw new HttpRequestException("Нет связи с ВК");
        }

        return body.Contains(ProfileUnavailable)
            ? new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"access_token":"token","user_id":1}""", Encoding.UTF8, "application/json"),
            }
            : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("") };
    }
}
