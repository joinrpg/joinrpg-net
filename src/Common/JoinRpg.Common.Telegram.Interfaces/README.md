# JoinRpg.Common.Telegram.Interfaces

Нейтральные контракты Telegram Bot API без зависимости от `Telegram.Bot` и ASP.NET Core.
Пакет содержит фабрику сервисов, DTO сообщений и чатов, структурные результаты и ошибки,
а также контракт явной подготовки HTML. Реализация и DI-регистрация находятся в пакете
`JoinRpg.Common.Telegram`.

Нужен `net11.0`. Все типы находятся в namespace `JoinRpg.Common.Telegram`; числовой
`TelegramChatId`, адресат `TelegramSendTarget` (чат + тема форума `TelegramMessageThreadId`) и
`TelegramHtmlString` переиспользуются из `JoinRpg.Common.PrimitiveTypes`.

## Установка

Для приложения обычно достаточно установить реализацию — контракты подключатся транзитивно:

```
dotnet add package JoinRpg.Common.Telegram
```

Если библиотеке нужны только контракты (например, для собственной реализации или fake в тестах):

```
dotnet add package JoinRpg.Common.Telegram.Interfaces
```

## Фабрика и `botKey`

```csharp
ITelegramSender sender = telegramServiceFactory.GetSender();
ITelegramBotInfoProvider botInfo = telegramServiceFactory.GetBotInfo(TelegramBotKey.Parse("main"));
```

Сигнатуры фабрики:

```csharp
ITelegramSender GetSender(TelegramBotKey? botKey = null);
ITelegramBotInfoProvider GetBotInfo(TelegramBotKey? botKey = null);
```

`ITelegramSender` только отправляет. `ITelegramBotInfoProvider` даёт сведения о боте и его чатах:
`getMe`, недавние чаты, сведения о чате по id или username и права публикации. `GetRecentChatsAsync` использует `getUpdates` и поэтому
несовместим с webhook и long polling того же бота.

`TelegramBotKey` создаётся через `Parse` или неявное приведение из строки: они обрезают пробелы и
отклоняют пустую строку (позиционный конструктор этого не делает). `null` выбирает default-бота; ключ
сравнивается с `Telegram:BotKey` ordinal case-sensitive, при несовпадении реализация выбрасывает
`ArgumentException` до сетевого вызова. Идентификатор бота (`TelegramBotOptions.BotId`,
`TelegramBotInfo.Id`) — `TelegramChatId` из PrimitiveTypes: бот в Telegram — обычный пользователь.

Результаты (`TelegramSendResult` и другие) — closed-иерархии: switch по ним компилятор проверяет на
исчерпываемость без ветки `_`. Первая версия поддерживает одного бота, но новый код должен получать сервисы через фабрику,
чтобы последующий переход на несколько ботов не менял прикладные сигнатуры.

## Отправка и ошибки

```csharp
var message = new TelegramOutgoingMessage(
    new TelegramChatId(123456789),
    "Текст сообщения",
    TelegramTextFormat.PlainText);
TelegramSendResult result = await sender.SendAsync(message, cancellationToken);
```

Поддерживаются `PlainText`, `Html` и `MarkdownV2`. `DisableLinkPreview` по умолчанию `true`.
Получатель — `TelegramSendTarget`: чат и необязательная тема форума супергруппы (`TelegramMessageThreadId`). `TelegramChatId` неявно преобразуется в `TelegramSendTarget` без темы.
Результат — `TelegramSendSucceeded` с `MessageId`, `TelegramSendDisabled` либо
`TelegramSendFailed` с `TelegramError`.

`TelegramError` содержит `Kind`, HTTP/Telegram-коды, техническое `Description`, вычисляемое
`IsRetryable` и optional `RetryAfter`. `RateLimited` и `TemporaryUnavailable` повторяемы;
`InvalidMessage`, `ChatNotFound`, `RecipientBlocked`, `Forbidden`, `AuthenticationFailed` и
`Unknown` — нет. `IsRetryable` не гарантирует отсутствие дубля после обрыва ответа. Отмена
токеном вызывающего пробрасывается как `OperationCanceledException`.

Конфигурация и регистрация transport находятся в `JoinRpg.Common.Telegram`, а нейтральные
`TelegramBotOptions` и `TelegramProxyOptions` — в этом пакете контрактов: секция `Telegram`
содержит `BotId`, `BotSecret`, optional `BotKey`, `Enabled` и `Proxy`; настроенная корневая секция
`OutboundProxy` заменяет `Telegram:Proxy`. Один вызов реализации
делает не более одной попытки Bot API; очередь и повторы принадлежат приложению.

`TelegramDiagnostics.MeterName` содержит общее имя meter `JoinRpg.Common.Telegram` для
OpenTelemetry-регистраций без зависимости от реализации.

## HTML

`ITelegramHtmlPreparer.Prepare(string html)` принимает уже полностью собранный HTML и возвращает
`TelegramHtmlString`. Реализация очищает разметку по Telegram allowlist и безопасно сокращает
видимый текст до 4096 символов в UTF-16 code units, как считает Telegram. Блочные теги она
заменяет текстом: абзацы и списки отделяет пустой строкой, пункты списков получают маркер «• »
или номер, `<br>` становится переносом (подробнее — README `JoinRpg.Common.Telegram`). Вызов явный:
`SendAsync` не санитизирует и не обрезает текст.
Preparer не обрабатывает PlainText и MarkdownV2.

## Bot info и чаты

`ITelegramBotInfoProvider.GetMeAsync` возвращает `TelegramBotInfoSucceeded`,
`TelegramBotInfoDisabled` или `TelegramBotInfoFailed`.

`ITelegramBotInfoProvider.CheckAccessAsync` возвращает `Allowed`, `NotMember`, `NoPostingRights` или
`Unknown` внутри `TelegramChatAccessSucceeded`; Disabled и ошибка транспорта имеют отдельные
типы результата.

`ITelegramBotInfoProvider.GetChatAsync` по `TelegramChatId` или по username публичного чата
возвращает `TelegramChatInfoSucceeded` с `TelegramChatInfo` (id, название, тип, включены ли темы форума),
`TelegramChatInfoNotFound` (чат не найден, недоступен боту или это личный чат), `TelegramChatInfoDisabled`
или `TelegramChatInfoFailed`.

`GetRecentChatsAsync` — разовый discovery групп, супергрупп и каналов по `my_chat_member`, а не
полный список или постоянная история. Telegram хранит updates около 24 часов и возвращает не более
100 подходящих updates; updates не подтверждаются. Метод нельзя без согласования совмещать с
webhook или другим потребителем той же очереди updates.

Полные примеры подключения, обработки результатов и настройки proxy — в README пакета
`JoinRpg.Common.Telegram`.
