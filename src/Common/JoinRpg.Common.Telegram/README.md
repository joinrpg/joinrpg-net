# JoinRpg.Common.Telegram

Интеграция с Telegram Bot API: отправка сообщений, информация о боте, разовый поиск недавних
чатов, проверка прав публикации и явная подготовка Telegram HTML. Публичные контракты находятся в
`JoinRpg.Common.Telegram.Interfaces` и не содержат типы `Telegram.Bot`.

Нужен `net11.0`. Пакет использует [Telegram.Bot](https://github.com/TelegramBots/Telegram.Bot)
в runtime, но намеренно не передаёт его compile assets потребителю. Для входящих updates,
webhook/long polling и Telegram Login Widget этот пакет не предназначен.

Зависимость от Telegram.Bot объявлена точной версией: Telegram.Bot ломает бинарную совместимость
даже в патч-версиях, и с другой версией пакет падает в runtime с `MissingMethodException`. Не
подключайте Telegram.Bot в свой проект отдельно другой версией и не обновляйте его в обход пакета:
новую версию Telegram.Bot приносит обновление `JoinRpg.Common.Telegram`. Если ваш код сам использует
Telegram.Bot, держите его ровно на той же версии. NU1608 или NU1605 о Telegram.Bot при restore —
признак рассинхрона.

## Установка и регистрация

```
dotnet add package JoinRpg.Common.Telegram
```

```csharp
using JoinRpg.Common.Telegram;

services.AddLogging();
services.AddJoinRpgTelegram(builder.Configuration);
```

`AddJoinRpgTelegram` привязывает `TelegramBotOptions` к секции `Telegram`, настраивает
`IHttpClientFactory`, регистрирует `ITelegramServiceFactory` и `ITelegramHtmlPreparer`.
Создавать `TelegramBotClient` вручную не нужно.

```json
{
  "Telegram": {
    "BotId": 123456,
    "BotSecret": "replace-with-bot-secret",
    "BotKey": "default",
    "Enabled": true,
    "Proxy": {
      "Address": "socks5://proxy.example.com:1080"
    }
  }
}
```

| Параметр | Обязателен | Описание |
|---|---|---|
| `BotId` | при включённой интеграции | Числовой id бота, первая часть токена (`{BotId}:{BotSecret}`). |
| `BotSecret` | при включённой интеграции | Секретная часть токена, выданная BotFather. Не выводится в логи. |
| `BotKey` | нет | Ключ настроенного default-бота для именованного доступа через фабрику. |
| `Enabled` | нет | `false` отключает интеграцию; `true` требует оба credential. Без значения полные credentials включают интеграцию, полностью отсутствующие отключают, частичные дают ошибку конфигурации. |
| `Proxy` | нет | HTTP/SOCKS proxy; без секции явного proxy нет, действуют системные настройки (`HTTPS_PROXY`, `ALL_PROXY`). |

В `Proxy` обязателен `Address` (`http://host:port`, `socks4://host:port` или
`socks5://host:port`). Optional `Username` и `Password` задают аутентификацию proxy; пароль
используется только вместе с именем пользователя и не выводится в логи.

Если в корне конфигурации задан непустой `OutboundProxy:Address`, вместо `Telegram:Proxy` берётся
секция `OutboundProxy` с теми же полями — одна настройка proxy на всё приложение. Она заменяет
`Telegram:Proxy` целиком: `Username` и `Password` из старой секции не подмешиваются.

## Фабрика и `botKey`

```csharp
var factory = serviceProvider.GetRequiredService<ITelegramServiceFactory>();
ITelegramSender sender = factory.GetSender();
ITelegramBotInfoProvider botInfo = factory.GetBotInfo(TelegramBotKey.Parse("default"));
```

Оба метода принимают `TelegramBotKey? botKey = null`. `null` выбирает default-бота; ключ должен
ordinal case-sensitive совпадать с `Telegram:BotKey`, иначе фабрика выбрасывает
`ArgumentException` до сетевого вызова. В первой версии настроен один бот; неизвестный ключ не
подменяется default-ботом.

`AddJoinRpgTelegram` регистрирует в DI только `ITelegramServiceFactory` и `ITelegramHtmlPreparer`:
`ITelegramSender` и `ITelegramBotInfoProvider` напрямую не внедряются, чтобы выбор бота нельзя было
обойти. В тестах потребителей подменяйте фабрику.

## Отправка

```csharp
var message = new TelegramOutgoingMessage(
    new TelegramChatId(123456789),
    "Обычный текст",
    TelegramTextFormat.PlainText);

TelegramSendResult result = await sender.SendAsync(message, cancellationToken);

switch (result)
{
    case TelegramSendSucceeded succeeded:
        logger.LogInformation("Telegram message {MessageId} sent", succeeded.MessageId);
        break;
    case TelegramSendDisabled:
        break;
    case TelegramSendFailed failed:
        logger.LogWarning(
            "Telegram error {Kind}; retryable={IsRetryable}; retry after={RetryAfter}",
            failed.Error.Kind,
            failed.Error.IsRetryable,
            failed.Error.RetryAfter);
        break;
}
```

`TelegramTextFormat` поддерживает `PlainText`, `Html` и `MarkdownV2`. Текст передаётся без скрытой
очистки, сокращения или разбиения. `DisableLinkPreview` по умолчанию `true`; установите `false`,
чтобы разрешить preview. Тема из `Target.MessageThreadId` передаётся как `message_thread_id` — сообщение уходит
в тему форума супергруппы.

Один `SendAsync` выполняет не более одной попытки Bot API и не содержит автоматического retry.
Очередь, cooldown и ограничение числа попыток принадлежат приложению. При `RateLimited` используйте
`Error.RetryAfter` как минимальную задержку, если Telegram её вернул. Даже повторяемая ошибка не
исключает дубль: Telegram мог принять сообщение до обрыва ответа.

### Результаты и ошибки

Успех — `TelegramSendSucceeded(MessageId)`, выключенная интеграция — `TelegramSendDisabled`,
сбой — `TelegramSendFailed(Error)`. Disabled не выполняет HTTP-запрос и не является успешной
отправкой.

| `TelegramErrorKind` | `IsRetryable` | Типичная причина |
|---|---|---|
| `InvalidMessage` | нет | Ошибочный запрос или разметка, пустой/слишком длинный текст. |
| `ChatNotFound` | нет | Чат не найден. |
| `RecipientBlocked` | нет | Пользователь заблокировал бота. |
| `Forbidden` | нет | Остальные запреты Bot API. |
| `AuthenticationFailed` | нет | Недействительный токен/ошибка конфигурации. |
| `RateLimited` | да | HTTP 429; может быть заполнен `RetryAfter`. |
| `TemporaryUnavailable` | да | 5xx, сетевой сбой или внутренний timeout. |
| `Unknown` | нет | Неизвестный ответ транспорта. |

`TelegramError` также содержит `HttpStatusCode`, `TelegramErrorCode` и техническое `Description`.
Отмена токеном вызывающего пробрасывается как `OperationCanceledException`, а не превращается в
результат. Неожиданные ошибки программирования также не маскируются под обычный ответ Telegram.

## Явная подготовка HTML

```csharp
var preparer = serviceProvider.GetRequiredService<ITelegramHtmlPreparer>();
TelegramHtmlString prepared = preparer.Prepare(finalHtml);

var message = new TelegramOutgoingMessage(
    chatId,
    prepared.Contents,
    TelegramTextFormat.Html);
var result = await sender.SendAsync(message, cancellationToken);
```

Передавайте **полный финальный HTML**, включая заголовки, footer и ссылки. Preparer нормализует
блочные элементы и переносы строк, оставляет только Telegram allowlist, раскрывает entities для
подсчёта видимого текста и при необходимости безопасно сокращает его с `...` до общего лимита 4096
символов. Длина считается в UTF-16 code units, как в Telegram: эмодзи занимает два символа.
Теги, entities, surrogate pairs и URL в атрибутах не разрываются. Сообщение не разбивается
на части.

Telegram не понимает блочные теги, поэтому preparer заменяет их текстом, и обычный HTML (например,
от Markdig) можно передавать как есть, без собственных заплаток:

- абзацы, списки, цитаты и `pre` отделяются пустой строкой, `div` и пункты списка —
  одиночным переносом; переносы, которые стояли между блоками в исходном HTML, не учитываются;
- пункт списка получает маркер: `• ` в `ul`, номер в `ol` с учётом атрибута `start`, в том числе
  во вложенных списках (без отступа);
- `<br>` превращается в перенос, а `<br>`, за которым уже идёт перенос (`<br />\n` от Markdig), —
  не удваивается;
- больше одной пустой строки подряд схлопывается в одну, кроме содержимого `pre`;
- заголовки `h1`–`h6` и таблицы Telegram не поддерживает — они удаляются целиком, вместе с текстом.

Собственную подготовку блоков (маркеры в `li`, переносы после `</p>`) перед preparer делать
не нужно: маркеры, вставленные внутрь `li`, задвоятся.

`SendAsync` сам не вызывает preparer. PlainText и MarkdownV2 этот сервис не обрабатывает; экранирование
MarkdownV2 остаётся ответственностью приложения.

## Bot info

```csharp
TelegramBotInfoResult result = await factory.GetBotInfo().GetMeAsync(cancellationToken);
if (result is TelegramBotInfoSucceeded succeeded)
{
    var id = succeeded.BotInfo.Id;
    var username = succeeded.BotInfo.Username;
}
```

Возможны также `TelegramBotInfoDisabled` и `TelegramBotInfoFailed` с тем же `TelegramError`.

## Недавние чаты и права публикации

```csharp
TelegramRecentChatsResult recent = await factory.GetBotInfo().GetRecentChatsAsync(cancellationToken);
if (recent is TelegramRecentChatsSucceeded succeeded)
{
    foreach (TelegramBotChat chat in succeeded.Chats)
    {
        // ChatId, Title, Kind (Channel, Group или Supergroup)
    }
}

TelegramChatAccessResult access = await factory.GetBotInfo().CheckAccessAsync(chatId, cancellationToken);
if (access is TelegramChatAccessSucceeded accessSucceeded)
{
    TelegramChatAccessStatus status = accessSucceeded.Status;
}
```

`CheckAccessAsync` использует `getChat` и `getChatMember`. `Allowed` означает необходимые права
публикации, `NotMember` — бота нет в чате, `NoPostingRights` — прав недостаточно, `Unknown` —
состояние нельзя надёжно определить. Disabled и transport/API failure возвращаются отдельными
`TelegramChatAccessDisabled` и `TelegramChatAccessFailed`.

`GetChatAsync(chatId)` и `GetChatAsync(username)` используют `getChat` (username — с `@` или без) и
читают только id, тип, название, username и `is_forum`. Ответ 400/403 и личный чат дают
`TelegramChatInfoNotFound`, некорректный username — тоже, без запроса в Telegram. Закрытый чат Telegram отдаёт, только если бот в нём состоит.

`GetRecentChatsAsync` делает один `getUpdates` только с `allowed_updates=["my_chat_member"]`, без
offset и без подтверждения updates. Возвращаются группы, супергруппы и каналы, где последний статус
бота — member/administrator; private chats отбрасываются, дубликаты объединяются по chat id.

Это **не полный список чатов и не постоянная история**: Telegram хранит updates около 24 часов и
возвращает не более 100 подходящих updates. Повторное чтение не подтверждает и не сдвигает очередь,
но метод несовместим с webhook или другим потребителем той же очереди updates без отдельного
согласования.

## Health check и телеметрия

Реализация пишет технические логи и метрики в meter `JoinRpg.Common.Telegram`, не требуя
OpenTelemetry SDK. Его имя опубликовано как `TelegramDiagnostics.MeterName` в пакете контрактов.
Текст сообщения, BotSecret, полный токен и пароль proxy в них не попадают.

Health check `"Telegram client"` регистрирует `AddJoinWebPlatform` из `JoinRpg.Common.WebInfrastructure`
у всех хостов платформы. Health check вызывает `GetMeAsync` через default-фабрику: `Healthy` при успехе,
`Degraded` при Disabled, `Unhealthy` при ошибке; хост без `AddJoinRpgTelegram` получает
`Healthy` («Not configured»). Тег `ready` по умолчанию не
добавляется. `AddJoinOpenTelemetry()` подключает meter к общей телеметрии; WebInfrastructure не
ссылается на реализацию Telegram.
