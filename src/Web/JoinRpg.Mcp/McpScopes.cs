namespace JoinRpg.Mcp;

/// <summary>
/// Scope, которые принимает эндпоинт /mcp. Публикуются в Protected Resource Metadata
/// (RFC 9728 §2) — именно оттуда клиент узнаёт, что запрашивать у IdPortal.
/// </summary>
/// <remarks>
/// Значения обязаны совпадать с <c>JoinRpgScopes</c> в <c>JoinRpg.IdPortal.OAuthServer</c>.
/// Общего кода между Portal и IdPortal нет — это контракт токена, как и claim
/// <c>projects</c> в <see cref="McpAuthContext"/>. Если строк станет больше, стоит вынести
/// их в общий проект (например, JoinRpg.Common.WebInfrastructure, на который ссылаются обе
/// стороны), чтобы они не разъехались.
/// </remarks>
internal static class McpScopes
{
    /// <summary>
    /// Чтение. Отдельно у читающих инструментов не проверяется: без него в согласии нет выбора проектов,
    /// и <see cref="McpAuthContext.EnsureProjectGranted"/> откажет в любом проекте.
    /// </summary>
    public const string Read = "joinrpg.read";

    /// <summary>
    /// Запись персонажей. В IdPortal scope есть (ADR012), но /mcp его пока не использует:
    /// инструментов, которые пишут персонажей, нет.
    /// </summary>
    public const string CharactersWrite = "joinrpg.characters.write";

    /// <summary>Отправка комментариев от имени мастера — <c>add_comment</c>.</summary>
    public const string CommentsWrite = "joinrpg.comments.write";

    /// <summary>
    /// Что публикуется в Protected Resource Metadata — только то, что сервер действительно
    /// умеет. Недостающее клиент может добрать и по ходу: через <c>scope</c> в заголовке
    /// <c>WWW-Authenticate</c> у того инструмента, которому не хватило прав (<see cref="McpScopeChallenge"/>).
    /// </summary>
    /// <remarks>
    /// Рекламировать <see cref="CharactersWrite"/> раньше времени вредно с двух сторон. Клиент
    /// начинает просить у IdPortal права, которых у него может не быть, и тогда падает весь
    /// вход целиком (<c>invalid_request</c>, ID2051) — именно так и вышло при подключении
    /// Claude Code к dev. А пользователь видит на экране согласия «создание и правка
    /// персонажей» у сервера, который персонажей не пишет.
    ///
    /// По той же причине новый scope сначала должен начать выдавать IdPortal, и только потом его
    /// можно добавлять сюда (порядок выкатки — ADR012 §4).
    /// </remarks>
    public static readonly string[] Advertised = [Read, CommentsWrite];

    /// <summary>
    /// Что клиенту запросить, чтобы получить <paramref name="scope"/>. Клиент запросит ровно это, а без
    /// <see cref="Read"/> на экране согласия нет выбора проектов, и новый токен не дал бы доступа ни к одному.
    /// </summary>
    public static string ForStepUp(string scope) => $"{Read} {scope}";

    public static string GetMissingScopeMessage(string scope)
        => $"Приложению не выдано право {scope}, без него этот инструмент не работает. "
            + "Подключите приложение заново и разрешите это право на экране согласия.";
}
