using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.Telegram;

/// <summary>Исходящее сообщение для <see cref="ITelegramSender.SendAsync"/>.</summary>
/// <param name="Target">
/// Получатель: чат (пользователь, группа или канал) и, для форума, тема. Из <see cref="TelegramChatId"/>
/// преобразуется неявно — отправка в чат без темы.
/// </param>
/// <param name="Text">
/// Текст в формате <paramref name="Format"/>. Отправляется как есть: экранирование, санитизация и
/// сокращение до лимита Telegram — забота вызывающего кода.
/// </param>
/// <param name="Format">Формат разметки <paramref name="Text"/>.</param>
public sealed record TelegramOutgoingMessage(
    TelegramSendTarget Target,
    string Text,
    TelegramTextFormat Format)
{
    /// <summary>Не показывать превью ссылок. По умолчанию <see langword="true"/>.</summary>
    public bool DisableLinkPreview { get; init; } = true;
}

/// <summary>Формат разметки текста сообщения — <c>parse_mode</c> в Bot API.</summary>
public enum TelegramTextFormat
{
    /// <summary>Текст без разметки.</summary>
    PlainText,

    /// <summary>
    /// HTML из allowlist Telegram. Произвольный HTML сначала пропускают через
    /// <see cref="ITelegramHtmlPreparer"/>.
    /// </summary>
    Html,

    /// <summary>MarkdownV2; экранирование спецсимволов — забота вызывающего кода.</summary>
    MarkdownV2,
}

/// <summary>Ошибка Bot API или транспорта.</summary>
/// <param name="Kind">Категория ошибки; по ней решают, повторять ли запрос.</param>
/// <param name="HttpStatusCode">
/// HTTP-статус ответа (для ошибок Bot API — <c>error_code</c>, обычно совпадающий с ним);
/// <see langword="null"/>, если ответа не было.
/// </param>
/// <param name="TelegramErrorCode">Поле <c>error_code</c> из ответа Bot API, если оно было.</param>
/// <param name="Description">Техническое описание для логов. Не показывать пользователю.</param>
/// <param name="RetryAfter">
/// Сколько ждать перед повтором — <c>retry_after</c> из ответа Bot API, обычно при
/// <see cref="TelegramErrorKind.RateLimited"/>.
/// </param>
public sealed record TelegramError(
    TelegramErrorKind Kind,
    int? HttpStatusCode,
    int? TelegramErrorCode,
    string? Description,
    TimeSpan? RetryAfter)
{
    /// <summary>
    /// Имеет ли смысл повторить запрос позже: <see cref="TelegramErrorKind.RateLimited"/> или
    /// <see cref="TelegramErrorKind.TemporaryUnavailable"/>. Не гарантирует отсутствие дубля, если
    /// запрос дошёл, а ответ потерялся.
    /// </summary>
    public bool IsRetryable => Kind is TelegramErrorKind.RateLimited or TelegramErrorKind.TemporaryUnavailable;
}

/// <summary>Категория ошибки Telegram.</summary>
public enum TelegramErrorKind
{
    /// <summary>Bot API отклонил запрос (HTTP 400): например, некорректная разметка или пустой текст.</summary>
    InvalidMessage,

    /// <summary>Чат не найден или бот о нём не знает (400 «chat not found»).</summary>
    ChatNotFound,

    /// <summary>Пользователь заблокировал бота (403 «bot was blocked by the user»).</summary>
    RecipientBlocked,

    /// <summary>Нет доступа к чату (HTTP 403): бота удалили из группы, нет прав и т. п.</summary>
    Forbidden,

    /// <summary>Неверный токен бота (HTTP 401). На токен некорректного формата Bot API отвечает 404 — это <see cref="Unknown"/>.</summary>
    AuthenticationFailed,

    /// <summary>Превышен лимит запросов (HTTP 429); см. <see cref="TelegramError.RetryAfter"/>.</summary>
    RateLimited,

    /// <summary>
    /// Временная недоступность: HTTP 5xx, сетевая ошибка или таймаут. Сюда же попадают ошибки транспорта,
    /// которые повтор не исправит, например отказ proxy в авторизации.
    /// </summary>
    TemporaryUnavailable,

    /// <summary>Ошибка, не попавшая в другие категории.</summary>
    Unknown,
}

/// <summary>
/// Результат <see cref="ITelegramSender.SendAsync"/>. Закрытая иерархия:
/// <see cref="TelegramSendSucceeded"/>, <see cref="TelegramSendDisabled"/> или <see cref="TelegramSendFailed"/>.
/// </summary>
public closed record TelegramSendResult;

/// <summary>Сообщение отправлено.</summary>
/// <param name="MessageId">Идентификатор сообщения в чате.</param>
public sealed record TelegramSendSucceeded(long MessageId) : TelegramSendResult;

/// <summary>Бот выключен в конфигурации, запрос не отправлялся.</summary>
public sealed record TelegramSendDisabled : TelegramSendResult;

/// <summary>Отправка не удалась.</summary>
/// <param name="Error">Ошибка Bot API или транспорта.</param>
public sealed record TelegramSendFailed(TelegramError Error) : TelegramSendResult;

/// <summary>Сведения о боте из <c>getMe</c>.</summary>
/// <param name="Id">Идентификатор бота.</param>
/// <param name="Username">Username бота без <c>@</c>.</param>
public sealed record TelegramBotInfo(TelegramChatId Id, string Username);

/// <summary>
/// Результат <see cref="ITelegramBotInfoProvider.GetMeAsync"/>. Закрытая иерархия:
/// <see cref="TelegramBotInfoSucceeded"/>, <see cref="TelegramBotInfoDisabled"/> или <see cref="TelegramBotInfoFailed"/>.
/// </summary>
public closed record TelegramBotInfoResult;

/// <summary>Сведения о боте получены.</summary>
/// <param name="BotInfo">Идентификатор и username бота.</param>
public sealed record TelegramBotInfoSucceeded(TelegramBotInfo BotInfo) : TelegramBotInfoResult;

/// <summary>Бот выключен в конфигурации, запрос не отправлялся.</summary>
public sealed record TelegramBotInfoDisabled : TelegramBotInfoResult;

/// <summary>Запрос не удался.</summary>
/// <param name="Error">Ошибка Bot API или транспорта.</param>
public sealed record TelegramBotInfoFailed(TelegramError Error) : TelegramBotInfoResult;

/// <summary>Чат, найденный <see cref="ITelegramBotInfoProvider.GetRecentChatsAsync"/>.</summary>
/// <param name="ChatId">Идентификатор чата.</param>
/// <param name="Title">Название чата; если его нет — username, если нет и его — идентификатор.</param>
/// <param name="Kind">Тип чата.</param>
public sealed record TelegramBotChat(TelegramChatId ChatId, string Title, TelegramChatKind Kind);

/// <summary>Тип группового чата или канала.</summary>
public enum TelegramChatKind
{
    /// <summary>Канал.</summary>
    Channel,

    /// <summary>Обычная группа.</summary>
    Group,

    /// <summary>Супергруппа.</summary>
    Supergroup,
}

/// <summary>
/// Результат <see cref="ITelegramBotInfoProvider.GetRecentChatsAsync"/>. Закрытая иерархия:
/// <see cref="TelegramRecentChatsSucceeded"/>, <see cref="TelegramRecentChatsDisabled"/> или
/// <see cref="TelegramRecentChatsFailed"/>.
/// </summary>
public closed record TelegramRecentChatsResult;

/// <summary>Discovery выполнен.</summary>
/// <param name="Chats">Найденные чаты, по одному на чат; может быть пустым.</param>
public sealed record TelegramRecentChatsSucceeded(IReadOnlyCollection<TelegramBotChat> Chats) : TelegramRecentChatsResult;

/// <summary>Бот выключен в конфигурации, запрос не отправлялся.</summary>
public sealed record TelegramRecentChatsDisabled : TelegramRecentChatsResult;

/// <summary>Запрос не удался.</summary>
/// <param name="Error">Ошибка Bot API или транспорта.</param>
public sealed record TelegramRecentChatsFailed(TelegramError Error) : TelegramRecentChatsResult;

/// <summary>Может ли бот публиковать в чате.</summary>
public enum TelegramChatAccessStatus
{
    /// <summary>Бот может публиковать сообщения.</summary>
    Allowed,

    /// <summary>Бот не состоит в чате, исключён или чат недоступен (любой ответ Bot API 400/403).</summary>
    NotMember,

    /// <summary>Бот в чате, но публиковать не может: в канале он не администратор с правом публикации, в группе ему запрещено писать.</summary>
    NoPostingRights,

    /// <summary>Права определить не удалось: Telegram не вернул нужных полей или тип чата не поддерживается.</summary>
    Unknown,
}

/// <summary>
/// Результат <see cref="ITelegramBotInfoProvider.CheckAccessAsync"/>. Закрытая иерархия:
/// <see cref="TelegramChatAccessSucceeded"/>, <see cref="TelegramChatAccessDisabled"/> или
/// <see cref="TelegramChatAccessFailed"/>.
/// </summary>
public closed record TelegramChatAccessResult;

/// <summary>Проверка выполнена.</summary>
/// <param name="Status">Статус доступа бота к чату.</param>
public sealed record TelegramChatAccessSucceeded(TelegramChatAccessStatus Status) : TelegramChatAccessResult;

/// <summary>Бот выключен в конфигурации, запрос не отправлялся.</summary>
public sealed record TelegramChatAccessDisabled : TelegramChatAccessResult;

/// <summary>Проверка не удалась из-за ошибки Bot API или транспорта.</summary>
/// <param name="Error">Ошибка Bot API или транспорта.</param>
public sealed record TelegramChatAccessFailed(TelegramError Error) : TelegramChatAccessResult;

/// <summary>Сведения о чате, полученные <c>ITelegramBotInfoProvider.GetChatAsync</c> по id или username.</summary>
/// <param name="ChatId">Идентификатор чата.</param>
/// <param name="Title">Название чата; если его нет — username, если нет и его — идентификатор.</param>
/// <param name="Kind">Тип чата.</param>
/// <param name="IsForum">В супергруппе включены темы (форум).</param>
public sealed record TelegramChatInfo(TelegramChatId ChatId, string Title, TelegramChatKind Kind, bool IsForum);

/// <summary>
/// Результат <c>ITelegramBotInfoProvider.GetChatAsync</c> по id или username. Закрытая иерархия:
/// <see cref="TelegramChatInfoSucceeded"/>, <see cref="TelegramChatInfoNotFound"/>,
/// <see cref="TelegramChatInfoDisabled"/> или <see cref="TelegramChatInfoFailed"/>.
/// </summary>
public closed record TelegramChatInfoResult;

/// <summary>Чат найден.</summary>
/// <param name="Chat">Сведения о чате.</param>
public sealed record TelegramChatInfoSucceeded(TelegramChatInfo Chat) : TelegramChatInfoResult;

/// <summary>
/// Чат не найден или недоступен боту (любой ответ Bot API 400/403), либо это личный чат.
/// </summary>
public sealed record TelegramChatInfoNotFound : TelegramChatInfoResult;

/// <summary>Бот выключен в конфигурации, запрос не отправлялся.</summary>
public sealed record TelegramChatInfoDisabled : TelegramChatInfoResult;

/// <summary>Запрос не удался из-за ошибки Bot API или транспорта.</summary>
/// <param name="Error">Ошибка Bot API или транспорта.</param>
public sealed record TelegramChatInfoFailed(TelegramError Error) : TelegramChatInfoResult;
