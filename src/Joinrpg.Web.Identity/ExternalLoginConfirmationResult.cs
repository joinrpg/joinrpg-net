namespace Joinrpg.Web.Identity;

/// <summary>
/// Результат подтверждения создания аккаунта по внешнему логину
/// (<c>AccountController.ExternalLoginConfirmation</c>).
/// </summary>
public abstract record ExternalLoginConfirmationResult
{
    /// <summary>Аккаунт создан, логин привязан, вход выполнен.</summary>
    public sealed record SignedIn(JoinIdentityUser User) : ExternalLoginConfirmationResult;

    /// <summary>Информация о внешнем логине потерялась (истёк external-cookie): показываем страницу ошибки.</summary>
    public sealed record ExternalLoginMissing : ExternalLoginConfirmationResult;

    /// <summary>Во внешнем логине нет email-claim: без email аккаунт не создать.</summary>
    public sealed record EmailMissing : ExternalLoginConfirmationResult;

    /// <summary><see cref="IdentityResult"/> неуспеха CreateAsync/AddLoginAsync: показываем ошибки в форме.</summary>
    public sealed record IdentityFailed(IdentityResult Result) : ExternalLoginConfirmationResult;
}
