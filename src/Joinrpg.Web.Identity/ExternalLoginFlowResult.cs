namespace Joinrpg.Web.Identity;

/// <summary>
/// Результат обработки колбэка внешнего логина (<c>AccountController.ExternalLoginCallback</c>).
/// Контроллер (а в перспективе — страница IdPortal) маппит его в ответ пользователю.
/// </summary>
public abstract record ExternalLoginFlowResult
{
    /// <summary>Вход выполнен. <see cref="User"/> может быть null, если пользователь не нашёлся по привязке.</summary>
    public sealed record SignedIn(JoinIdentityUser? User) : ExternalLoginFlowResult;

    public sealed record LockedOut : ExternalLoginFlowResult;

    /// <summary>Внешний логин уже привязан к другому аккаунту: показываем страницу конфликта.</summary>
    public sealed record AccountConflict(string LoginProviderDisplayName, string Email) : ExternalLoginFlowResult;

    /// <summary>Аккаунт не найден: просим пользователя подтвердить создание нового.</summary>
    public sealed record ConfirmationRequired(string LoginProviderName, string? ReturnUrl) : ExternalLoginFlowResult;

    /// <summary>Информация о внешнем логине не получена (как раньше — редирект на страницу входа).</summary>
    public sealed record Failed : ExternalLoginFlowResult;

    /// <summary>Неожиданная ошибка Identity (как раньше — «Lockout»-страница).</summary>
    public sealed record UnexpectedError : ExternalLoginFlowResult;
}
