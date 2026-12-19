using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

/// <summary>
/// Сведения о боте и его чатах: <c>getMe</c>, недавние чаты, сведения о чате по id или username и права публикации. Экземпляр получают через
/// <see cref="ITelegramServiceFactory.GetBotInfo"/>.
/// </summary>
/// <remarks>
/// Методы не повторяют запросы автоматически. Выключенный бот даёт результат <c>Disabled</c>,
/// ошибки Bot API и сети — результат <c>Failed</c> с <see cref="TelegramError"/>. Отмена токеном
/// вызывающего кода пробрасывается как <see cref="OperationCanceledException"/>; неожиданные
/// исключения не перехватываются.
/// </remarks>
public interface ITelegramBotInfoProvider
{
    /// <summary>
    /// Запрашивает у Bot API (<c>getMe</c>) идентификатор и username бота. Годится для проверки токена
    /// и доступности Telegram, например в health check.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="TelegramBotInfoSucceeded"/>, <see cref="TelegramBotInfoDisabled"/> или
    /// <see cref="TelegramBotInfoFailed"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Отмена через <paramref name="cancellationToken"/>.</exception>
    Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Разовый discovery групп, супергрупп и каналов по <c>my_chat_member</c> через <c>getUpdates</c>
    /// без offset: окно около 24 часов и не больше 100 updates, а не полный список чатов.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Возвращаются чаты, где по последнему update у бота статус <c>member</c> или <c>administrator</c>. Личные
    /// чаты не возвращаются. Updates не подтверждаются, поэтому повторный вызов вернёт их снова.
    /// </para>
    /// <para>
    /// Несовместим с webhook и long polling того же бота: у Telegram одна очередь updates на бота.
    /// При включённом webhook <c>getUpdates</c> вернёт ошибку, а при одновременном long polling Telegram
    /// прерывает один из конкурирующих запросов (409 Conflict) — в том числе основной цикл получения
    /// сообщений. Кроме того, Telegram запоминает переданный <c>allowed_updates=[my_chat_member]</c> как
    /// настройку бота: polling или webhook, не задающие <c>allowed_updates</c> явно, после этого перестанут
    /// получать остальные типы updates. Не вызывайте в приложениях, которые сами принимают updates.
    /// </para>
    /// </remarks>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="TelegramRecentChatsSucceeded"/> со списком чатов (возможно, пустым),
    /// <see cref="TelegramRecentChatsDisabled"/> или <see cref="TelegramRecentChatsFailed"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Отмена через <paramref name="cancellationToken"/>.</exception>
    Task<TelegramRecentChatsResult> GetRecentChatsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Проверяет, может ли бот публиковать сообщения в чате (<c>getChat</c> и <c>getChatMember</c>).
    /// </summary>
    /// <remarks>
    /// В канале нужны права администратора с <c>can_post_messages</c>. В группе учитываются ограничения
    /// бота и права участников по умолчанию. Любой ответ Bot API с кодом 400 или 403 (бот не в чате, чат не
    /// найден, некорректный идентификатор) трактуется как <see cref="TelegramChatAccessStatus.NotMember"/>,
    /// а не как ошибка, поэтому <see cref="TelegramChatAccessFailed"/> бывает только при прочих ошибках.
    /// </remarks>
    /// <param name="chatId">Идентификатор чата.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="TelegramChatAccessSucceeded"/> со статусом доступа, <see cref="TelegramChatAccessDisabled"/>
    /// или <see cref="TelegramChatAccessFailed"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Отмена через <paramref name="cancellationToken"/>.</exception>
    Task<TelegramChatAccessResult> CheckAccessAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Запрашивает сведения о групповом чате или канале по идентификатору (<c>getChat</c>).
    /// </summary>
    /// <remarks>
    /// Telegram отдаёт сведения о закрытом чате, только если бот в нём состоит. Ответ Bot API с кодом 400
    /// или 403 и личный чат дают <see cref="TelegramChatInfoNotFound"/>.
    /// </remarks>
    /// <param name="chatId">Идентификатор чата.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="TelegramChatInfoSucceeded"/>, <see cref="TelegramChatInfoNotFound"/>,
    /// <see cref="TelegramChatInfoDisabled"/> или <see cref="TelegramChatInfoFailed"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Отмена через <paramref name="cancellationToken"/>.</exception>
    Task<TelegramChatInfoResult> GetChatAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Запрашивает сведения о публичном групповом чате или канале по username (<c>getChat</c> с <c>@username</c>).
    /// </summary>
    /// <remarks>
    /// Ответ Bot API с кодом 400 или 403, личный чат и некорректный username (пустой или не из латиницы, цифр
    /// и подчёркивания) дают <see cref="TelegramChatInfoNotFound"/>; некорректный username в Telegram не отправляется.
    /// </remarks>
    /// <param name="username">Username чата, с <c>@</c> в начале или без; пробелы по краям обрезаются.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>
    /// <see cref="TelegramChatInfoSucceeded"/>, <see cref="TelegramChatInfoNotFound"/>,
    /// <see cref="TelegramChatInfoDisabled"/> или <see cref="TelegramChatInfoFailed"/>.
    /// </returns>
    /// <exception cref="OperationCanceledException">Отмена через <paramref name="cancellationToken"/>.</exception>
    Task<TelegramChatInfoResult> GetChatAsync(
        string username,
        CancellationToken cancellationToken = default);
}
