namespace JoinRpg.IdPortal.Client.OAuth;

/// <summary>Приложения, которым текущий пользователь дал доступ к своему аккаунту.</summary>
public interface IConnectedAppsClient
{
    Task<IReadOnlyList<ConnectedAppViewModel>> GetAppsAsync();

    /// <summary>Отзывает у приложения весь доступ текущего пользователя.</summary>
    Task RevokeAsync(string applicationId);
}

/// <param name="ApplicationId">Внутренний id приложения, не <c>client_id</c>.</param>
/// <param name="DisplayName">Название, которое приложение задало себе само.</param>
/// <param name="CimdHost">Домен CIMD-документа; <c>null</c> — клиента завёл администратор.</param>
/// <param name="IsLongTerm">Сохраняется ли доступ до отзыва.</param>
/// <param name="GrantedAt">Когда выдано последнее согласие; <c>null</c> — неизвестно.</param>
public record ConnectedAppViewModel(
    string ApplicationId,
    string DisplayName,
    string? CimdHost,
    OAuthScopeSet Scopes,
    bool IsLongTerm,
    IReadOnlyList<ConnectedAppProjectViewModel> Projects,
    DateTimeOffset? GrantedAt);

/// <param name="Name">Название проекта; <c>null</c>, если проект недоступен.</param>
public record ConnectedAppProjectViewModel(int ProjectId, string? Name, ConnectedAppProjectState State);

/// <summary>Проект из согласия мог уйти в архив, а пользователь — перестать быть в нём мастером.</summary>
public enum ConnectedAppProjectState
{
    Active,
    Archived,
    NotMaster,
    Unavailable,
}

public record RevokeConnectedAppRequest(string ApplicationId);
