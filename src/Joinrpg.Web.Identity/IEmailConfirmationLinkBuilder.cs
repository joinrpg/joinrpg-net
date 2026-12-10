namespace Joinrpg.Web.Identity;

/// <summary>
/// Строит абсолютную ссылку на страницу подтверждения email для письма после регистрации.
/// Реализация своя у каждого хоста (Portal, IdPortal).
/// </summary>
public interface IEmailConfirmationLinkBuilder
{
    /// <param name="userId">Id пользователя.</param>
    /// <param name="code">Токен подтверждения, уже закодированный в Base64Url.</param>
    /// <param name="returnUrl">Куда вернуть пользователя после подтверждения; null — не передавать.</param>
    string BuildConfirmEmailLink(UserIdentification userId, string code, string? returnUrl);
}
