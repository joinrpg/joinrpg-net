using System.ComponentModel.DataAnnotations;
using JoinRpg.IdPortal.Client.OAuth;

namespace JoinRpg.IdPortal.Client.OAuthAdmin;

/// <summary>
/// Управление OAuth-клиентами в админке. Если сервер отказал и объяснил почему, методы бросают
/// <c>ServerProblemException</c>.
/// </summary>
public interface IOAuthClientsClient
{
    Task<IReadOnlyList<OAuthClientListItem>> GetClientsAsync();
    Task<OAuthClientDetails> GetClientAsync(string clientId);

    /// <returns>Секрет конфиденциального клиента, у публичного — <c>null</c>.</returns>
    Task<string?> CreateAsync(OAuthClientModel client);

    /// <returns>Новый секрет, если раньше его не было (публичный клиент стал конфиденциальным), иначе <c>null</c>.</returns>
    Task<string?> UpdateAsync(OAuthClientModel client);

    Task DeleteAsync(string clientId);

    /// <returns>Новый секрет, старый перестаёт работать.</returns>
    Task<string> RegenerateSecretAsync(string clientId);

    /// <returns>Секрет.</returns>
    Task<string> CreateResourceServerAsync(OAuthResourceServerModel resourceServer);
}

public record OAuthClientListItem(
    string ClientId,
    string? DisplayName,
    string? ClientType,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> RedirectUris);

/// <param name="IsCimd">Клиент подключился сам, его данные берутся из документа по адресу client_id — править их нельзя.</param>
public record OAuthClientDetails(bool IsCimd, OAuthClientModel Client);

/// <summary>Форма создания и правки клиента. Те же ограничения проверяет сервер.</summary>
public class OAuthClientModel
{
    [Required(ErrorMessage = "Укажите Client ID")]
    [MaxLength(100, ErrorMessage = "Client ID не должен превышать 100 символов")]
    [Display(Name = "Client ID")]
    public string ClientId { get; set; } = "";

    [MaxLength(200, ErrorMessage = "Название не должно превышать 200 символов")]
    [Display(Name = "Название")]
    public string? DisplayName { get; set; } = "";

    [Required(ErrorMessage = "Укажите хотя бы один Redirect URI")]
    [Display(Name = "Redirect URIs (по одному на строку)")]
    public string RedirectUris { get; set; } = "";

    /// <summary>
    /// <c>null</c> — поля не было в запросе (вкладка открыта до его появления), и сервер оставляет прежние адреса (#6380).
    /// Поэтому форма передаёт строку всегда, а пустая убирает и адреса, и право на выход.
    /// </summary>
    [Display(
        Name = "Адреса возврата после выхода (по одному на строку)",
        Description = "post_logout_redirect_uri: куда вернуть пользователя, который вышел на сайте клиента. "
            + "Оставьте пустым, если клиент не использует выход через JoinRpg.")]
    public string? PostLogoutRedirectUris { get; set; }

    [Display(Name = "Тип клиента")]
    public OAuthClientTypeChoice ClientType { get; set; } = OAuthClientTypeChoice.Confidential;

    [Required(ErrorMessage = "Выберите хотя бы один scope.")]
    public OAuthScopeSet Scopes { get; set; } = new();

    public bool AllowRefreshToken { get; set; } = true;
}

public class OAuthResourceServerModel
{
    [Required(ErrorMessage = "Укажите Client ID")]
    [MaxLength(100, ErrorMessage = "Client ID не должен превышать 100 символов")]
    [Display(Name = "Client ID")]
    public string ClientId { get; set; } = "";

    [MaxLength(200, ErrorMessage = "Название не должно превышать 200 символов")]
    [Display(Name = "Название")]
    public string? DisplayName { get; set; } = "";
}

/// <summary>Копия серверного OAuthClientType с подписями для формы.</summary>
public enum OAuthClientTypeChoice
{
    [Display(Name = "Confidential", Description = "Клиент может безопасно хранить секрет (веб-сервер)")]
    Confidential,

    [Display(Name = "Public", Description = "Нативное приложение/CLI без надёжного хранилища секрета — защита PKCE")]
    Public,
}

/// <summary>Клиент, с которым выполняется действие. В теле, а не в пути: client_id бывает URL.</summary>
public record OAuthClientRequest(string ClientId);

public record OAuthClientSecretResponse(string? Secret);
