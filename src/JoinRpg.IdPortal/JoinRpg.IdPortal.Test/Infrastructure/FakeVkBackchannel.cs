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

    /// <summary>Код, с которым вход удаётся. У каждого <paramref name="vkId"/> свой аккаунт ВК с <see cref="GetEmail"/>.</summary>
    public static string SuccessCode(long vkId) => SuccessPrefix + vkId;

    public static string GetEmail(long vkId) => $"vk-{vkId}@joinrpg.ru";

    private const string SuccessPrefix = "success-";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);

        if (body.Contains(TokenThrows))
        {
            throw new HttpRequestException("Нет связи с ВК");
        }

        if (body.Contains(ProfileUnavailable))
        {
            return Json("""{"access_token":"token","user_id":1}""");
        }

        // Код из запроса токена становится самим токеном, а токен приходит в запросе профиля
        if (TryGetVkId(body, out var vkId))
        {
            return Json($$"""{"access_token":"{{SuccessCode(vkId)}}","user_id":{{vkId}},"email":"{{GetEmail(vkId)}}"}""");
        }

        return TryGetVkId(request.RequestUri?.Query ?? "", out vkId)
            ? Json($$"""{"response":[{"id":{{vkId}},"first_name":"Иван","last_name":"Тестов"}]}""")
            : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("") };
    }

    private static bool TryGetVkId(string text, out long vkId)
    {
        vkId = 0;
        var start = text.IndexOf(SuccessPrefix, StringComparison.Ordinal);
        return start >= 0
            && long.TryParse(string.Concat(text.Skip(start + SuccessPrefix.Length).TakeWhile(char.IsAsciiDigit)), out vkId);
    }

    private static HttpResponseMessage Json(string content)
        => new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
}
