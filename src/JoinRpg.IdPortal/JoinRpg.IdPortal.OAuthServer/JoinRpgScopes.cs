namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>
/// OAuth scopes for MCP/LLM clients (ADR012), as opposed to the standard OIDC scopes.
/// </summary>
public static class JoinRpgScopes
{
    public const string Read = "joinrpg.read";
    public const string CharactersWrite = "joinrpg.characters.write";

    /// <summary>Комментарии от имени мастера в обсуждениях выбранных проектов.</summary>
    public const string CommentsWrite = "joinrpg.comments.write";

    /// <summary>Правка сюжетов выбранных проектов: название, теги, краткое содержание и TODO.</summary>
    public const string PlotsWrite = "joinrpg.plots.write";

    /// <summary>Все joinrpg-scope: доступ к данным проектов, который вправе запросить MCP-клиент.</summary>
    public static readonly string[] All = [Read, CharactersWrite, CommentsWrite, PlotsWrite];

    public static bool IsJoinRpgScope(string scope) => scope.StartsWith("joinrpg.", StringComparison.Ordinal);
}
