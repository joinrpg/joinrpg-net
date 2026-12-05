namespace Joinrpg.Web.Identity.Telegram;

public enum TelegramAuthorizationResult
{
    InvalidHash,
    MissingFields,
    InvalidAuthDateFormat,
    TooOld,
    Valid
}
