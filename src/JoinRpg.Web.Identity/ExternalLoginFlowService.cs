using System.Security.Claims;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Web.Identity;

/// <summary>
/// Сценарий входа через внешний логин (VK): общий для Portal (<c>AccountController</c>)
/// и IdPortal (страница внешнего логина). Проверка external-cookie
/// (<c>HttpContext.AuthenticateAsync(ExternalScheme)</c>) остаётся у вызывающего —
/// сервис начинается с <see cref="Microsoft.AspNetCore.Identity.SignInManager{JoinIdentityUser}.GetExternalLoginInfoAsync(string)"/>.
/// </summary>
public class ExternalLoginFlowService(
    JoinSignInManager signInManager,
    JoinUserManager userManager,
    ExternalLoginProfileExtractor profileExtractor,
    ILogger<ExternalLoginFlowService> logger)
{
    /// <summary>
    /// Обработка колбэка внешнего логина. Построчный перенос <c>AccountController.ExternalLoginCallback</c>
    /// начиная с <c>GetExternalLoginInfoAsync()</c>: вход по привязке, матчинг по email
    /// (автоподтверждение и автопривязка), иначе — предложение создать аккаунт.
    /// </summary>
    public async Task<ExternalLoginFlowResult> HandleExternalLoginCallbackAsync(string? returnUrl, CancellationToken ct)
    {
        var loginInfo = await signInManager.GetExternalLoginInfoAsync();
        if (loginInfo == null)
        {
            return new ExternalLoginFlowResult.Failed();
        }

        // Sign in the user with this external login provider if the user already has a login
        var result = await signInManager.ExternalLoginSignInAsync(loginInfo.LoginProvider, loginInfo.ProviderKey, isPersistent: true);

        var email = loginInfo.Principal.FindFirstValue(ClaimTypes.Email);

        // У нас не получилось зайти, давайте посмотрим по email
        if (!result.Succeeded && !string.IsNullOrWhiteSpace(email))
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user != null)
            {
                // Возможно не получается зайти, т.к. email не подтвержден.
                if (!user.EmaiLConfirmed)
                {
                    logger.LogInformation("Пользователь входит через {loginProvider} / {loginProviderKey}, но у него не подтвержден email {email}. Он соответствует тому, что отдает {loginProvider}, подтверждаем.",
                        loginInfo.LoginProvider, loginInfo.ProviderKey, email, loginInfo.LoginProvider);
                    var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
                    var confirmResult = await userManager.ConfirmEmailAsync(user, token);
                    if (!confirmResult.Succeeded)
                    {
                        logger.LogError("Не удалось автоматически подтвердить email {email} пользователю {userId} при входе через {loginProvider} / {loginProviderKey}: {confirmResult}",
                            email, user.Id, loginInfo.LoginProvider, loginInfo.ProviderKey, confirmResult);
                    }
                }

                // Возможно не получается зайти, т.к. логин не привязан к этому аккаунту
                var externalLogins = await userManager.GetLoginsAsync(user);

                if (!externalLogins.Any(el => el.ProviderKey == loginInfo.ProviderKey && el.LoginProvider == loginInfo.LoginProvider))
                {
                    logger.LogInformation("Привязываем привязки {loginProvider} / {loginProviderKey} к аккаунту {userId}",
                        loginInfo.LoginProvider, loginInfo.ProviderKey, user.Id);

                    var addLoginResult = await userManager.AddLoginAsync(user, loginInfo);
                    if (!addLoginResult.Succeeded)
                    {
                        if (addLoginResult.Errors.Any(e => e.Code == "LoginAlreadyAssociated"))
                        {
                            var existingOwner = await userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
                            logger.LogWarning("Не удалось привязать {loginProvider} / {loginProviderKey} к аккаунту {userId} (email {email}), т.к. этот внешний логин уже привязан к аккаунту {existingOwnerId}",
                                loginInfo.LoginProvider, loginInfo.ProviderKey, user.Id, email, existingOwner?.Id);
                            return new ExternalLoginFlowResult.AccountConflict(
                                loginInfo.ProviderDisplayName ?? loginInfo.LoginProvider,
                                email);
                        }

                        logger.LogError("Неожиданная ошибка при привязке {loginProvider} / {loginProviderKey} к аккаунту {userId}: {loginResult}",
                            loginInfo.LoginProvider, loginInfo.ProviderKey, user.Id, addLoginResult);
                        return new ExternalLoginFlowResult.UnexpectedError();
                    }
                }

                result = await signInManager.ExternalLoginSignInAsync(loginInfo.LoginProvider, loginInfo.ProviderKey, isPersistent: true);
                if (result.Succeeded)
                {
                    await profileExtractor.TryExtractProfile(user, loginInfo, ct);
                }
                else
                {
                    logger.LogWarning("Неожиданная ошибка при повторном логине после привязки {loginProvider} / {loginProviderKey} к аккаунту {userId}: {loginResult}",
                        loginInfo.LoginProvider, loginInfo.ProviderKey, user.Id, result);
                    return new ExternalLoginFlowResult.UnexpectedError();
                }
            }
        }

        if (result.Succeeded)
        {
            var loggedInUser = await userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
            if (loggedInUser is not null)
            {
                await profileExtractor.TryExtractProfile(loggedInUser, loginInfo, ct);
            }
            return new ExternalLoginFlowResult.SignedIn(loggedInUser);
        }

        if (result.IsLockedOut)
        {
            var existingOwner = await userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
            logger.LogWarning("Вход через {loginProvider} / {loginProviderKey} (email {email}) вернул IsLockedOut. Этот внешний логин привязан к аккаунту {existingOwnerId}",
                loginInfo.LoginProvider, loginInfo.ProviderKey, email, existingOwner?.Id);
            return new ExternalLoginFlowResult.LockedOut();
        }

        if (result.RequiresTwoFactor)
        {
            throw new NotSupportedException();
        }

        // Привязка есть, а войти нельзя (например, email не подтверждён): регистрация, скорее всего, закончится ошибкой привязки (#7000)
        var loginOwner = await userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
        if (loginOwner is not null)
        {
            logger.LogWarning("Предлагаем регистрацию через {loginProvider} / {loginProviderKey}, хотя этот внешний логин уже привязан к аккаунту {existingOwnerId} (email подтверждён: {existingOwnerEmailConfirmed}). Результат входа: {loginResult}",
                loginInfo.LoginProvider, loginInfo.ProviderKey, loginOwner.Id, loginOwner.EmaiLConfirmed, result);
        }

        // If the user does not have an account, then prompt the user to create an account
        return new ExternalLoginFlowResult.ConfirmationRequired(loginInfo.LoginProvider, returnUrl);
    }

    /// <summary>
    /// Подтверждение создания аккаунта по внешнему логину. Построчный перенос
    /// <c>AccountController.ExternalLoginConfirmation</c>: проверки
    /// <c>User.Identity?.IsAuthenticated</c> и <c>ModelState.IsValid</c> остаются у вызывающего.
    /// </summary>
    public async Task<ExternalLoginConfirmationResult> ConfirmExternalLoginAsync(string? returnUrl, CancellationToken ct)
    {
        // Get the information about the user from the external login provider
        var loginInfo = await signInManager.GetExternalLoginInfoAsync();
        if (loginInfo == null)
        {
            return new ExternalLoginConfirmationResult.ExternalLoginMissing();
        }

        var email = loginInfo.Principal.FindFirstValue(ClaimTypes.Email);

        if (email is null)
        {
            return new ExternalLoginConfirmationResult.EmailMissing();
        }

        LogIfEmailNotWellFormed(loginInfo.LoginProvider, email);

        var user = new JoinIdentityUser() { UserName = email };
        var result = await userManager.CreateAsync(user);
        if (!result.Succeeded)
        {
            // Только коды: в описаниях ошибок Identity есть email
            logger.LogWarning("Не удалось создать аккаунт при регистрации через {loginProvider} / {loginProviderKey}: {identityErrorCodes}",
                loginInfo.LoginProvider, loginInfo.ProviderKey, GetErrorCodes(result));
            return new ExternalLoginConfirmationResult.IdentityFailed(result);
        }

        result = await userManager.AddLoginAsync(user, loginInfo);
        if (!result.Succeeded)
        {
            var existingOwner = await userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);
            logger.LogError("Аккаунт {userId} создан, но привязать к нему {loginProvider} / {loginProviderKey} не удалось: {identityErrorCodes}. Аккаунт остался без привязки (#7000). Этот внешний логин привязан к аккаунту {existingOwnerId}",
                user.Id, loginInfo.LoginProvider, loginInfo.ProviderKey, GetErrorCodes(result), existingOwner?.Id);
            return new ExternalLoginConfirmationResult.IdentityFailed(result);
        }

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmResult = await userManager.ConfirmEmailAsync(user, token);
        if (!confirmResult.Succeeded)
        {
            logger.LogError("Не удалось подтвердить email нового аккаунта {userId} при регистрации через {loginProvider} / {loginProviderKey}: {identityErrorCodes}",
                user.Id, loginInfo.LoginProvider, loginInfo.ProviderKey, GetErrorCodes(confirmResult));
        }

        await signInManager.SignInAsync(user, isPersistent: true);

        await profileExtractor.TryExtractProfile(user, loginInfo, ct);
        return new ExternalLoginConfirmationResult.SignedIn(user);
    }

    private static string GetErrorCodes(IdentityResult result) => string.Join(", ", result.Errors.Select(e => e.Code));

    /// <summary>
    /// Аккаунт по внешнему логину создаётся с email от провайдера как есть (#4936).
    /// Пишем предупреждение, если адрес не проходит <see cref="Email.IsWellFormed"/>, чтобы увидеть,
    /// случается ли это на самом деле. Адрес целиком не логируем — только домен.
    /// </summary>
    private void LogIfEmailNotWellFormed(string loginProvider, string email)
    {
        if (Email.IsWellFormed(email))
        {
            return;
        }

        var at = email.LastIndexOf('@');
        var emailDomain = at >= 0 ? email[(at + 1)..] : null;
        logger.LogWarning(
            "Внешний логин {loginProvider} вернул email, не проходящий строгую проверку (домен {emailDomain}, есть @: {emailHasAt}, пробелы по краям: {emailHasOuterWhitespace}). Создание аккаунта не блокируем.",
            loginProvider, emailDomain, at >= 0, email.Length != email.Trim().Length);
    }
}
