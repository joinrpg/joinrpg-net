namespace JoinRpg.Common.Telegram;

/// <summary>
/// Отправка сообщений через Bot API (<c>sendMessage</c>). Экземпляр получают через
/// <see cref="ITelegramServiceFactory.GetSender"/>.
/// </summary>
public interface ITelegramSender
{
    /// <summary>
    /// Отправляет одно сообщение. Делает не больше одной попытки: очередь, повторы и соблюдение
    /// <see cref="TelegramError.RetryAfter"/> остаются за вызывающим кодом.
    /// </summary>
    /// <remarks>
    /// Текст уходит как есть: метод не санитизирует HTML и не сокращает длинный текст. HTML из
    /// произвольного источника сначала пропускают через <see cref="ITelegramHtmlPreparer.Prepare"/>.
    /// Даже при <see cref="TelegramError.IsRetryable"/> повтор может привести к дублю, если сообщение
    /// было доставлено, а ответ потерялся. Неожиданные исключения, кроме ошибок Bot API и сети,
    /// не перехватываются.
    /// </remarks>
    /// <param name="message">Сообщение: чат, текст, формат разметки и настройки превью ссылок.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="TelegramSendSucceeded"/> с идентификатором сообщения, <see cref="TelegramSendDisabled"/>,
    /// если бот выключен в конфигурации, или <see cref="TelegramSendFailed"/> с ошибкой Bot API или транспорта.
    /// </returns>
    /// <exception cref="OperationCanceledException">Отмена через <paramref name="cancellationToken"/>.</exception>
    Task<TelegramSendResult> SendAsync(
        TelegramOutgoingMessage message,
        CancellationToken cancellationToken = default);
}
