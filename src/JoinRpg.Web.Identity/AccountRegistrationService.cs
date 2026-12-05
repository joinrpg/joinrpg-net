using System.Text;
using JoinRpg.Services.Interfaces.Notification;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Web.Identity;

/// <summary>
/// Регистрация по email/паролю и подтверждение email. Работает в IdPortal; Portal временно вызывает
/// только <see cref="ConfirmEmailAsync"/> — для кодов, которые выпустил сам до переезда регистрации (#6378).
/// Капча, валидация формы и показ результата остаются у вызывающего.
/// </summary>
public class AccountRegistrationService(
    JoinUserManager userManager,
    IAccountEmailService<JoinIdentityUser> emailService,
    IEmailConfirmationLinkBuilder linkBuilder,
    ILogger<AccountRegistrationService> logger)
{
    /// <summary>
    /// Создаёт аккаунт и отправляет письмо подтверждения. Вход не выполняется:
    /// без подтверждённого email войти нельзя (<c>RequireConfirmedEmail</c>).
    /// </summary>
    public async Task<RegistrationResult> RegisterAsync(string email, string password, string? returnUrl)
    {
        var trimmedEmail = email.Trim();

        // Проверка адреса — после поиска: если форму обошли, владельцу старого адреса, не проходящего
        // проверку ниже, честнее сказать «уже зарегистрирован», чем «некорректный email»
        if (await userManager.FindByNameAsync(trimmedEmail) is not null)
        {
            return new RegistrationResult.AlreadyRegistered(trimmedEmail);
        }

        // Форма проверяет то же самое, но на клиента не полагаемся: адрес вроде user.@example.com
        // Identity пропустит, а почтовый сервис отвергнет — письмо подтверждения не уйдёт (#4936).
        if (!Email.IsWellFormed(trimmedEmail))
        {
            return new RegistrationResult.Failed(IdentityResult.Failed(new IdentityError
            {
                Code = nameof(IdentityErrorDescriber.InvalidEmail),
                Description = "Некорректный email",
            }));
        }

        var user = new JoinIdentityUser { UserName = trimmedEmail };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return new RegistrationResult.Failed(result);
        }

        await SendConfirmationEmailAsync(user, returnUrl);

        return new RegistrationResult.Created(user);
    }

    /// <summary>
    /// Отправляет письмо со ссылкой подтверждения email. Токен в ссылке кодируется Base64Url.
    /// </summary>
    public async Task SendConfirmationEmailAsync(JoinIdentityUser user, string? returnUrl)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        // Письмо — plain text, поэтому ссылку не HTML-кодируем: иначе & превратится в &amp;
        var callbackUrl = linkBuilder.BuildConfirmEmailLink(new UserIdentification(user.Id), code, returnUrl);

        await emailService.ConfirmEmail(user, callbackUrl);
    }

    /// <summary>
    /// Подтверждает email по коду из письма. Код может быть в Base64Url (письма с общего сервиса)
    /// или сырым токеном Identity (письма, отправленные Portal раньше) — принимаем оба.
    /// </summary>
    public async Task<bool> ConfirmEmailAsync(UserIdentification userId, string code)
    {
        var user = await userManager.FindByIdAsync(userId.Value.ToString());
        if (user is null)
        {
            logger.LogWarning("Подтверждение email для несуществующего пользователя {userId}", userId);
            return false;
        }

        if (TryDecodeBase64Url(code) is { } decodedToken
            && (await userManager.ConfirmEmailAsync(user, decodedToken)).Succeeded)
        {
            return true;
        }

        var result = await userManager.ConfirmEmailAsync(user, code);
        if (result.Succeeded)
        {
            return true;
        }

        foreach (var err in result.Errors)
        {
            logger.LogWarning("Ошибка при подтверждении email (Code={accountErrorCode}: {description}", err.Code, err.Description);
        }
        return false;
    }

    private static string? TryDecodeBase64Url(string code)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
