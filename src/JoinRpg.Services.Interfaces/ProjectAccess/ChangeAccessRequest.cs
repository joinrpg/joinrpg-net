namespace JoinRpg.Services.Interfaces.ProjectAccess;

public class ChangeAccessRequest : AccessRequestBase
{
    /// <summary>Ключи для внешних приложений — заменяют прежние целиком.</summary>
    public required IReadOnlyCollection<MasterExternalKey> ExternalKeys { get; set; }
}
