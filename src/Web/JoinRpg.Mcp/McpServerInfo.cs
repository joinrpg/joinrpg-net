using JoinRpg.Common.WebInfrastructure;
using ModelContextProtocol.Protocol;

namespace JoinRpg.Mcp;

/// <summary>
/// Как сервер представляется клиенту (<c>serverInfo</c>). Без этого SDK подставляет значения по умолчанию.
/// </summary>
/// <remarks>
/// Значения укладываются в ограничения MCP Server Card (SEP-2127): имя — reverse-DNS с ровно одним «/»,
/// заголовок и описание — до 100 символов. Карточки пока нет (#6730); когда появится, она не должна
/// противоречить <c>serverInfo</c>, поэтому брать данные надо отсюда.
///
/// Описание может увидеть человек в интерфейсе клиента. Оно на русском, потому что аудитория
/// русскоязычная; пометка TODO[Localize] в этом проекте не ставится (ADR012 §7, §8).
/// </remarks>
internal static class McpServerInfo
{
    public static Implementation Create(JoinRpgHostNamesOptions hostNames) => new()
    {
        Name = "ru.joinrpg/mcp",
        Title = "JoinRpg",
        Version = AppVersionInfo.Current.Version,
        Description = "Персонажи, группы, поля, заявки, комментарии и сюжеты ваших ролевых игр на joinrpg.ru",
        WebsiteUrl = $"https://{hostNames.MainHost}/",
    };
}
