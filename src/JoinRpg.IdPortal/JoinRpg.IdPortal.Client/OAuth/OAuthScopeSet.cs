namespace JoinRpg.IdPortal.Client.OAuth;

/// <summary>
/// Набор прав OAuth-приложения. Имена scope знает только сервер (<c>OAuthScopeMapper</c>).
/// </summary>
public record OAuthScopeSet
{
    public bool OpenId { get; set; }
    public bool Email { get; set; }
    public bool Phone { get; set; }
    public bool Profile { get; set; }

    public bool JoinRpgRead { get; set; }
    public bool JoinRpgCharactersWrite { get; set; }
    public bool JoinRpgCommentsWrite { get; set; }
    public bool JoinRpgPlotsWrite { get; set; }

    /// <summary>Есть ли доступ к данным проектов.</summary>
    public bool HasJoinRpgScopes() => JoinRpgRead || JoinRpgCharactersWrite || JoinRpgCommentsWrite || JoinRpgPlotsWrite;
}
