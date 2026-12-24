namespace JoinRpg.Common.Postbox;

/// <summary>Отправка готовых писем через Yandex Cloud Postbox.</summary>
public interface IPostboxSender
{
    /// <summary>Отправляет одно письмо одному получателю.</summary>
    /// <param name="message">Письмо.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="SendingResult.Success"/> — Postbox принял письмо;
    /// <see cref="SendingResult.CommonFailure"/> — Postbox ответил ошибкой <c>LimitExceededException</c> (превышен лимит);
    /// <see cref="SendingResult.PermanentUserFailure"/> — Postbox отверг адрес получателя, повторять бессмысленно;
    /// <see cref="SendingResult.Skipped"/> — отправка выключена настройкой <see cref="PostboxOptions.Enabled"/>.
    /// </returns>
    /// <remarks>Остальные ошибки (сеть, неверные ключи, неподтверждённый отправитель) пробрасываются исключением.</remarks>
    Task<SendingResult> SendAsync(PostboxMessage message, CancellationToken cancellationToken);
}
