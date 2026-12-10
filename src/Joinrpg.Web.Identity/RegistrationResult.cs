namespace Joinrpg.Web.Identity;

/// <summary>
/// Результат регистрации по email/паролю (<see cref="AccountRegistrationService.RegisterAsync"/>).
/// </summary>
public closed record RegistrationResult
{
    /// <summary>Аккаунт создан, письмо подтверждения отправлено. Вход не выполняется — сначала подтверждение email.</summary>
    public sealed record Created(JoinIdentityUser User) : RegistrationResult;

    /// <summary>Пользователь с таким email уже есть. <see cref="Email"/> — очищенный от пробелов.</summary>
    public sealed record AlreadyRegistered(string Email) : RegistrationResult;

    /// <summary>Identity отказался создавать пользователя (например, пароль не прошёл проверку).</summary>
    public sealed record Failed(IdentityResult Result) : RegistrationResult;
}
