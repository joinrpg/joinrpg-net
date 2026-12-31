namespace JoinRpg.Portal.Infrastructure.Authentication;

/// <summary>Почему не удался вход через IdPortal. Уходит в адрес страницы ошибки.</summary>
public enum LoginFailureReason
{
    /// <summary>Прочие ошибки, в том числе вторая подряд потеря состояния входа.</summary>
    Unknown,

    /// <summary>IdPortal не отвечает.</summary>
    IdPortalUnavailable,

    /// <summary>IdPortal пользователя впустил, а Portal не может: аккаунта нет или его email не подтверждён.</summary>
    AccountNotAllowed,
}

public record LoginFailedViewModel(LoginFailureReason Reason, string? ReturnUrl);
