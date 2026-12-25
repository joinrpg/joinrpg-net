namespace JoinRpg.Common.Postbox;

/// <summary>Готовое письмо: отправка не меняет ни тему, ни текст.</summary>
public sealed record PostboxMessage
{
    /// <summary>Получатель.</summary>
    public required Email To { get; init; }

    /// <summary>Отправитель. Адрес или его домен должен быть подтверждён в Postbox.</summary>
    public required PostboxAddress From { get; init; }

    /// <summary>Адрес для ответа; <see langword="null"/> — ответ уйдёт отправителю.</summary>
    public PostboxAddress? ReplyTo { get; init; }

    /// <summary>Тема.</summary>
    public required string Subject { get; init; }

    /// <summary>Текстовая версия письма.</summary>
    public required string Text { get; init; }

    /// <summary>HTML-версия письма.</summary>
    public required string Html { get; init; }
}
