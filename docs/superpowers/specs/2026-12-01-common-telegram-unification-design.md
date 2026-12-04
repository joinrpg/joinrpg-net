# Унификация Telegram-клиента в JoinRpg.Common.Telegram — дизайн

Дата: 2026-12-01
Статус: согласовано пользователем; builder-check пройден

## Зачем

В JoinRpg и Bastilia Rating независимо поддерживаются обёртки над Telegram Bot API. Они решают
пересекающиеся задачи, но по-разному настраивают HTTP, классифицируют ошибки, обрабатывают отмену
и подготавливают HTML. Цель унификации — **одинаковое поведение транспорта**, а не только удаление
похожего кода.

Исследование потребителей показало, что общим ядром является исходящая отправка. JoinRpg также нужны
разовый discovery чатов и проверка прав публикации; их включаем в общий API. Полноценный Webhook/long
polling есть только в Bastilia, а Telegram Login Widget — только в JoinRpg: эти две возможности остаются
вне общей первой версии.

## Цели

- Автономный публикуемый транспорт для двух приложений, без ссылок на их доменные проекты.
- Отправка текста в числовой `TelegramChatId` с режимами PlainText, HTML и MarkdownV2.
- Явная настройка link preview; по умолчанию preview отключён, как сейчас в обоих приложениях.
- `CancellationToken` во всех сетевых операциях.
- Единый структурный результат: успех, отключённая интеграция или типизированная ошибка с
  retryability, исходными кодами и `RetryAfter`.
- Отсутствие типов `Telegram.Bot` в публичных контрактах.
- Один вызов `Send` выполняет не более одной попытки Bot API.
- Явная, отдельная от отправки подготовка Telegram HTML: очистка и безопасное сокращение.
- Общие логи, метрики, `getMe` и необязательный health check.
- Разовый discovery недавних чатов через `my_chat_member` без подтверждения updates.
- Получение `getChat`/`getChatMember` и нейтральная проверка возможности бота публиковать в чат/канал.
- Единая фабрика сервисов с `botKey`: уже в первой версии потребители используют контракт, совместимый
  с будущим мультиботом; несовпадающий непустой ключ отклоняется.
- Поддержка существующих `BotId`/`BotSecret`, HTTP/SOCKS proxy и учётных данных proxy.

## Не-цели

- Webhook, long polling, dispatch команд и собственные DTO входящих updates.
- Telegram Login Widget.
- Постоянный приём updates и любое подтверждение/сдвиг offset: общий discovery остаётся разовым запросом.
- Очередь, durable outbox, автоматический retry, idempotency и гарантия exactly-once delivery.
- Markdown-рендеринг, escaping MarkdownV2 и построение текстов сообщений.
- Одновременная настройка нескольких ботов. Фабрика с `botKey` публична сразу, но в первой версии принимает
  только ключ настроенного default-бота; внутренние named/keyed registrations не должны исключать расширение.
- Поддержка `@channelusername`, клавиатур, reply, threads, edit/delete и остальных возможностей Bot API
  без отдельного сценария.

## Анти-цели

Даже работающая отправка считается неудачной унификацией, если:

- пакет продолжает зависеть от `JoinRpg.Services.Interfaces`, `JoinRpg.Markdown` или домена Bastilia;
- выключенный Telegram возвращает ложный успех;
- транспорт незаметно повторяет запрос, санитизирует или обрезает сообщение;
- потребители вынуждены заново разбирать исключения `Telegram.Bot`, чтобы отличить 429 от блокировки;
- использование отправки требует подключить весь `JoinRpg.Common.WebInfrastructure`;
- `WebInfrastructure` начинает транзитивно распространять реализацию Telegram на всех своих потребителей.

## Текущее состояние и ограничения

### JoinRpg

- `JoinRpg.Common.Telegram` использует `Telegram.Bot`, но ссылается на `JoinRpg.Markdown` и
  `JoinRpg.Services.Interfaces` (`src/Common/JoinRpg.Common.Telegram/JoinRpg.Common.Telegram.csproj`).
- Отправка всегда использует HTML, отключает preview, скрыто санитизирует и обрезает текст и не принимает
  `CancellationToken` (`TelegramNotificationServiceImpl.cs`).
- Очередь уведомлений уже владеет попытками и cooldown. Автоматический retry внутри нового пакета создал бы
  второй независимый уровень повторов и дополнительный риск дублей.
- `SendingResult` различает успех, повторяемую/общую ошибку, постоянную ошибку и `Skipped`.
- Существующий HTML truncate режет исходную строку до санитизации и может разорвать тег или entity
  (`src/JoinRpg.Markdown/HtmlSanitizeFacade.cs`). Его нельзя переносить как безопасный алгоритм.
- Канальные сервисы переводятся на новый общий API. Login Widget должен продолжить работать после
  очистки публикуемого пакета, но не входит в него.

### Bastilia Rating

- Исходящий минимум — HTML, числовой chat id, отключённый preview и `CancellationToken`.
- Новости имеют собственный `NewsSendResult` и ручной retry; уведомления об ачивках и `/start` используют
  тот же transport, но webhook/polling остаются отдельной функциональностью.
- Portal уже подключает `JoinRpg.Common.WebInfrastructure`. Migrator тоже подключает его, но Telegram ему
  не нужен, поэтому ссылка `WebInfrastructure → реализация Telegram` нежелательна.
- `NewsHtmlRenderer` одновременно содержит прикладной Markdig pipeline и Telegram-подготовку. Markdig остаётся
  в приложении; общий preparer получает уже готовый HTML.
- До переноса webhook/polling прямая зависимость Bastilia от `Telegram.Bot` сохранится. Это ожидаемый
  переходный этап, а не нарушение границы нового исходящего API.

### Платформа и публикация

- Оба решения сейчас используют `net11.0`; отдельный multi-targeting без нового потребителя не требуется.
- Все Common-пакеты публикуются одной версионной линейкой.
- Каждый новый пакет требует `IsPackable=true`, README, CHANGELOG, PublicAPI-файлов и записи в
  `.github/workflows/nuget-publish.yml`.
- «Скрытие `Telegram.Bot`» означает отсутствие его типов в публичном API и в использовании приложениями.
  Runtime-зависимость обязана остаться в nuspec; `PrivateAssets=all` недопустим.

## Рассмотренные подходы

### A. Один пакет с внутренними компонентами

Sending, BotInfo, Html и Diagnostics находятся в одной сборке. Это минимальная инфраструктурная сложность,
но прикладные сервисы зависят от реализации, а send-only потребитель получает HTML-зависимости.

### B. Два пакета: transport и HTML

`JoinRpg.Common.Telegram` и `JoinRpg.Common.Telegram.Html` разделяют зависимости, но не отделяют контракты
от транспортной реализации. Для двух приложений, которым обоим нужен HTML, выгода пока небольшая.

### C. Полностью модульный набор

Отдельные Abstractions, Telegram.Bot implementation, AspNetCore integration и Html. Это даёт минимальные
зависимости, но требует четырёх пакетов ради небольшого API.

### D. Выбранный и скорректированный пользователем вариант

- `JoinRpg.Common.Telegram.Interfaces` — отдельный лёгкий пакет контрактов, включая фабрику по `botKey`.
- `JoinRpg.Common.Telegram` — отправка, bot info, discovery/права чатов, минимальная self-registration,
  HTML-preparer, логи и метрики.
- `JoinRpg.Common.WebInfrastructure` — только health check и подключение Telegram meter к общей телеметрии.

Выбран этот вариант: он сохраняет независимость прикладных сервисов от реализации и при этом не требует
отдельного AspNetCore integration package. Обязательная корректировка исходного предложения — основная
DI-регистрация находится в `Telegram`, а не в `WebInfrastructure`, иначе автономность теряется.

HTML размещается в `Telegram`, а не в `WebInfrastructure`: Telegram whitelist и лимит длины относятся к этой
интеграции и должны быть доступны без ASP.NET Core. Цена — зависимости санитайзера и временное сосуществование
старого и нового HTML API.

## Архитектура пакетов

```text
JoinRpg.Common.PrimitiveTypes
    ↑
JoinRpg.Common.Telegram.Interfaces
    ↑
JoinRpg.Common.Telegram
    → Telegram.Bot
    → Microsoft.Extensions.Http
    → HTML sanitizer/parser dependencies

JoinRpg.Common.WebInfrastructure
    → JoinRpg.Common.Telegram.Interfaces
    → существующие WebInfrastructure зависимости

Приложения/адаптеры → Telegram.Interfaces
Composition root приложений → Telegram + WebInfrastructure
```

Правила зависимостей:

- `Telegram.Interfaces` не ссылается на `Telegram.Bot`, ASP.NET Core или WebInfrastructure.
- `Telegram.Interfaces` ссылается на `PrimitiveTypes` и переиспользует существующие `TelegramChatId` и
  `TelegramHtmlString`, не создавая параллельные типы с теми же именами. Это решение проектировщика.
- `Telegram` не ссылается на WebInfrastructure, JoinRpg.Markdown или Services.*.
- `WebInfrastructure` ссылается только на `Telegram.Interfaces`, но не на реализацию `Telegram`; поэтому
  Migrator и другие Web-потребители не получают `Telegram.Bot` транзитивно.
- В `Telegram` зависимость `Telegram.Bot` должна исключать транзитивные compile assets (например,
  `PrivateAssets="compile"`), сохраняя runtime assets. Это проверяется упаковкой тестового потребителя.

## Публичные контракты

Точные имена record/class могут быть приведены к соседним соглашениям при реализации; семантика фиксирована.

### Фабрика по botKey

```csharp
public interface ITelegramServiceFactory
{
    ITelegramSender GetSender(string? botKey = null);
    ITelegramBotInfoProvider GetBotInfo(string? botKey = null);
}
```

- Null/пустой ключ выбирает единственного настроенного бота по умолчанию.
- Непустой ключ сравнивается с `TelegramBotOptions.BotKey` ordinal case-sensitive. При несовпадении фабрика
  выбрасывает `ArgumentException` до сетевого вызова; неизвестный ключ не подменяется default-ботом.
- В первой версии настроен один бот, но все новые потребители получают сервисы через эту фабрику. При
  появлении мультибота сигнатуры прикладных вызовов не изменятся.
- Фабрика не кэширует прикладные состояния и не создаёт скрытые дополнительные HTTP-клиенты.
- Фабрика сама создаёт sender и bot info из options бота и `IHttpClientFactory`. Эти сервисы не
  регистрируются в DI напрямую: иначе потребитель мог бы внедрить их в обход `botKey`, а фабрика не
  смогла бы попросить у контейнера сервис конкретного бота.
- `ITelegramHtmlPreparer` не зависит от бота и регистрируется отдельно.

### Отправка

```csharp
public interface ITelegramSender
{
    Task<TelegramSendResult> SendAsync(
        TelegramOutgoingMessage message,
        CancellationToken cancellationToken = default);
}

public sealed record TelegramOutgoingMessage(
    TelegramChatId ChatId,
    string Text,
    TelegramTextFormat Format)
{
    public bool DisableLinkPreview { get; init; } = true;
}

public enum TelegramTextFormat
{
    PlainText,
    Html,
    MarkdownV2,
}
```

- PlainText соответствует отсутствию parse mode; HTML и MarkdownV2 передаются без скрытого изменения текста.
- Нулевые аргументы и программно невозможные значения enum — обычные ошибки вызова, а не результат Telegram.
- `SendAsync` возвращает `MessageId` при успехе. Chat/date и остальные поля Telegram `Message` не публикуются
  без потребности.
- `SendAsync` не выполняет retry, не разбивает сообщение на части и не вызывает HTML-preparer.

### Результат и ошибки

Результат моделируется закрытой иерархией или эквивалентным discriminated union:

- `TelegramSendSucceeded(long MessageId)`;
- `TelegramSendDisabled`;
- `TelegramSendFailed(TelegramError Error)`.

`TelegramError` содержит:

- `TelegramErrorKind Kind`;
- вычисляемую `bool IsRetryable`;
- `int? HttpStatusCode` и/или код ошибки Telegram, если доступен;
- техническое описание для диагностики;
- `TimeSpan? RetryAfter`.

Минимальные значения `TelegramErrorKind`:

| Kind | Примеры | Retryable |
|---|---|---|
| `InvalidMessage` | невалидная разметка, пустой/слишком длинный текст, другой ошибочный запрос отправки | нет |
| `ChatNotFound` | известный ответ `chat not found` | нет |
| `RecipientBlocked` | известный ответ `bot was blocked by the user` | нет |
| `Forbidden` | остальные 403 | нет |
| `AuthenticationFailed` | 401/недействительный токен | нет без изменения конфигурации |
| `RateLimited` | 429 | да, с учётом `RetryAfter` |
| `TemporaryUnavailable` | 5xx, сетевой сбой, timeout не от cancellation вызывающего | да |
| `Unknown` | неизвестный ответ транспорта | нет по умолчанию |

- Классификация не должна использовать regex. Известные текстовые ответы Telegram сопоставляются явными
  ordinal/case-insensitive проверками; неизвестные ответы не угадываются по подстроке.
- Все прочие 400 при отправке считаются постоянной ошибкой запроса, а не поводом повторять кривую разметку.
- `429` не превращается в обычную ошибку: `RetryAfter` извлекается из параметров Telegram.
- `OperationCanceledException`, связанное с token вызывающего, пробрасывается наружу и не становится результатом.
- Timeout/cancellation внутри `HttpClient`, когда token вызывающего не отменён, становится
  `TemporaryUnavailable`.
- Ошибки программирования и неожиданные исключения не маскируются под ожидаемый `Unknown` без необходимости.
- `IsRetryable` не является гарантией отсутствия дубля: Telegram мог принять сообщение до обрыва ответа.

Техническое описание не считается локализованной UI-строкой. Приложения сами формируют русские сообщения.

### Bot info, discovery чатов и права публикации

Сведения о боте и его чатах объединены в `ITelegramBotInfoProvider`. Он отделён от
`ITelegramSender`, чтобы send-only fake не реализовывал ненужные методы. Отдельного сервиса чатов нет:
все три метода — запросы сведений, а не отправка. Discovery при этом не безобиден: он читает общую очередь
updates и сохраняет `allowed_updates=[my_chat_member]` как настройку бота, поэтому несовместим с
webhook/polling — это явно указано в XML-документации метода.

`GetMeAsync(CancellationToken)` возвращает собственный результат: `TelegramBotInfo` (id, username) при
успехе, Disabled либо тот же `TelegramError`.

```csharp
public interface ITelegramBotInfoProvider
{
    Task<TelegramBotInfoResult> GetMeAsync(CancellationToken cancellationToken = default);

    Task<TelegramRecentChatsResult> GetRecentChatsAsync(
        CancellationToken cancellationToken = default);

    Task<TelegramChatAccessResult> CheckAccessAsync(
        TelegramChatId chatId,
        CancellationToken cancellationToken = default);
}
```

`GetRecentChatsAsync`:

- вызывает `getUpdates` только с `allowed_updates: ["my_chat_member"]` и **без offset**;
- не подтверждает updates и не мешает повторному чтению, но несовместим с webhook/другим consumer той же
  очереди без отдельного согласования;
- возвращает только channel/group/supergroup, отбрасывает private chats;
- дедуплицирует по chat id, последний статус `my_chat_member` побеждает; доступны только `member` и
  `administrator`;
- возвращает `TelegramBotChat(ChatId, Title, Kind)` с title, fallback на username/chat id и нейтральным
  `TelegramChatKind`;
- явно документирует окно около 24 часов и лимит Telegram до 100 подходящих updates: это не полный список
  чатов и не постоянная история.

`CheckAccessAsync` последовательно использует `getChat` и `getChatMember` и возвращает нейтральный статус:

- `Allowed` — бот является member/administrator и имеет необходимые права;
- `NotMember` — бот отсутствует/удалён, включая известные 400/403 при проверке;
- `NoPostingRights` — администратор канала без `CanPostMessages` либо restricted без разрешения отправки;
- `Unknown` — состояние нельзя надёжно определить.

Для канала обязательно `CanPostMessages`; для группы применяются групповые разрешения и `CanSendMessages`,
channel-only поле не требуется. Результаты Disabled и transport/API failure используют тот же подход,
что отправка: отдельный Disabled и `TelegramError`, без исключений `Telegram.Bot` наружу. Технические ошибки
не превращаются в русские UI-строки общим пакетом.

Доменные `IChannelControlService`, CRUD каналов, фильтрация уже зарегистрированных чатов и авторизация
админки остаются в JoinRpg. Общий пакет возвращает только Telegram-факты и нейтральный access status.

### HTML-preparer

```csharp
public interface ITelegramHtmlPreparer
{
    TelegramHtmlString Prepare(string html);
}
```

Контракт находится в `Telegram.Interfaces`, реализация — в `Telegram`.

Операция последовательно:

1. Принимает **полный финальный HTML**, включая заголовки, footer и ссылки.
2. Нормализует поддерживаемые блочные элементы и переносы строк без regex.
3. Санитизирует HTML явным allowlist Telegram; Markdig и прикладной entity linking сюда не входят.
4. Вычисляет длину видимого текста после раскрытия entities.
5. Если текст превышает 4096 символов, безопасно сокращает его с суффиксом `...` в пределах общего лимита.

Сокращение выполняется после очистки над DOM/эквивалентной структурой, а не по индексу исходной строки.
Результат обязан сохранять валидные закрытые теги, корректные entities, не разрывать surrogate pairs и не
оставлять обрезанный URL в атрибуте. Суффикс добавляется вне обрезанного inline-элемента. Разбиения на
несколько сообщений нет.

`Prepare` не вызывается автоматически из `SendAsync`. PlainText и MarkdownV2 этот сервис не обрабатывает.

Публичный `IJoinTelegramHtmlSanitizer` из `WebInfrastructure.Interfaces` в первом выпуске не удаляется:
это уже опубликованный API. Он помечается устаревшим с указанием перехода, а приложения переводятся на
`ITelegramHtmlPreparer`. Удаление старого интерфейса и реализации — отдельное ломающее изменение после
отключения всех потребителей. В переходный период тесты обязаны выявить расхождение whitelist/результата.

## Конфигурация, HTTP и DI

В `Telegram` вводятся transport options, привязываемые к существующей секции `Telegram`:

- `BotId` и `BotSecret` сохраняются отдельно и объединяются только на границе `Telegram.Bot`;
- `BotKey` задаёт непустой ключ настроенного default-бота, если потребитель хочет использовать именованный
  доступ; null/пустой ключ в вызове фабрики означает этого default-бота;
- `Proxy` сохраняет Address, Username, Password и существующие HTTP/SOCKS-схемы;
- `BotName`, `AllowedTimeOffset` и настройки Login Widget не входят в transport options;
- `Enabled` имеет трёхсостоятельную семантику: явно false — Disabled; явно true — credentials обязательны;
  не задано — полностью отсутствующие credentials означают Disabled, полностью заданные — Enabled,
  частично заданные — ошибка конфигурации. Это решение проектировщика для совместимости текущих dev/prod
  конфигураций без использования `BotName` как признака работоспособности transport.

`AddJoinRpgTelegram(...)` находится в `Telegram` и:

- использует `IServiceCollection`, options validation и `IHttpClientFactory`;
- настраивает named/typed `HttpClient` и proxy через primary handler;
- не добавляет Polly, resilience handler или собственный retry;
- регистрирует `ITelegramServiceFactory` и один публичный default bot; внутри named options/client name
  не смешиваются между ботами, а фабрика строго проверяет непустой `botKey`;
- сервисы возвращают Disabled без сетевого вызова при выключенной интеграции;
- не логирует BotSecret, полный токен и пароль proxy.

Health registration `AddJoinRpgTelegramHealthCheck()` находится в WebInfrastructure. Health check получает
`ITelegramBotInfoProvider` через `ITelegramServiceFactory` с default-ключом:

- Healthy — `getMe` успешен;
- Degraded — Telegram отключён;
- Unhealthy — настроенный клиент не смог выполнить `getMe`;
- тег `ready` по умолчанию не добавляется: Telegram не должен блокировать readiness приложения.

## Диагностика

- Реализация использует `ILogger` и `System.Diagnostics.Metrics`, но не зависит от OpenTelemetry SDK.
- Общий meter называется `JoinRpg.Common.Telegram`; его имя доступно WebInfrastructure через лёгкий
  контракт/константу без ссылки на реализацию.
- Сохраняются основные метрики длительности и ошибок отправки (`telegram.send_duration_ms`,
  `telegram.send_errors`), добавляется низкокардинальный `error_type`/`error_kind`.
- WebInfrastructure подключает этот meter к существующей OpenTelemetry-регистрации.
- В логи и метрики не попадают текст сообщения, BotSecret, полный токен и пароль proxy. Chat id не используется
  как метка метрики.
- Прикладные метрики Bastilia (`news`, `achievement`, `welcome`) и доменные причины skip остаются в приложении.
  Старый logging decorator удаляется после переноса, чтобы не дублировать события.

## Адаптация JoinRpg

- Старые `ITelegramNotificationService`, `ITelegramNotificationServiceFactory` и `ITelegramBotChatsService`
  остаются временными прикладными контрактами. **Контракты и их временные реализации-адаптеры помечаются
  `[Obsolete]`** с указанием нового типа и планом удалить их в следующей итерации после перевода потребителей.
  Это относится только к переходным адаптерам, а не к постоянным доменным контрактам.
- Адаптер `ITelegramNotificationServiceFactory` делегирует получение sender в `ITelegramServiceFactory`,
  передавая `botKey` без отбрасывания. Несовпадающий непустой ключ по-прежнему приводит к исключению.
  Новые потребители сразу используют `ITelegramServiceFactory`, а не создают ещё один слой совместимости.
- Success → `SendingResult.Success`; Disabled → `SendingResult.Skipped`; ChatNotFound/RecipientBlocked/Forbidden
  и InvalidMessage → неповторяемый результат; TemporaryUnavailable/RateLimited → общий повторяемый сбой.
- В `SendingResult` добавляется optional `RetryAfter`. Очередь использует его как минимальную задержку
  следующей попытки/cooldown, не отменяя существующие jitter и ограничение попыток. Для 429 задержка не должна
  быть короче ответа Telegram.
- AuthenticationFailed обрабатывается как общая неисправность конфигурации, а не как ошибка конкретного чата.
- Все send-потребители постепенно переводятся на новый sender; временный адаптер позволяет не менять
  уведомления, рекламу и бюджетный отчёт одним большим PR.
- `TelegramChannelControlService` остаётся постоянным доменным адаптером: он переводит нейтральный
  `ITelegramBotInfoProvider.CheckAccessAsync` в `IChannelControlService` и потому **не помечается Obsolete**. Старая реализация
  прямых Bot API-вызовов заменяется общим `ITelegramBotInfoProvider`.
- Cancellation пробрасывается через `TelegramSenderJobService` и другие вызовы вместо `CancellationToken.None`.
- HTML-preparer вызывается над финальным сообщением до отправки. Старый скрытый вызов `SanitizeHtml` из
  transport удаляется.
- Login Widget validator и его options переносятся из публикуемого `JoinRpg.Common.Telegram` в
  identity/integration слой JoinRpg без перепроектирования. Он не входит в новый NuGet-пакет.

После миграции канальных сценариев прямой `Telegram.Bot` в JoinRpg остаётся только внутри нового пакета;
legacy channel-код не должен сохранять параллельную реализацию Bot API.

## Адаптация Bastilia Rating

- `TelegramNewsSender`, `AchievementGrantedNotifier` и отправка welcome получают `ITelegramSender` через
  `ITelegramServiceFactory`, включая `botKey` в месте разрешения сервиса.
- Доменные `ITelegramNewsSender`, `IAchievementGrantedNotifier` и `NewsSendResult` остаются собственными
  контрактами Bastilia. Disabled отображается в существующий Skipped/NotSent, а не в успех.
- `Retryable` заполняется из общего результата. Автоматический retry не добавляется; ручной сценарий новостей
  сохраняется.
- Старый `ITelegramBotApi` нельзя целиком адаптировать новым пакетом: updates/webhook возвращают
  `Telegram.Bot.Types.Update`. Отправка отделяется от входящего/control API; оставшийся код временно продолжает
  использовать Telegram.Bot. Если сохраняется временный send-адаптер к старому интерфейсу, он и соответствующий
  send-контракт помечаются `[Obsolete]`; постоянный на этом этапе webhook/polling-код не помечается лишь потому,
  что его унификация запланирована на будущее.
- Catch-блоки notifier/update handler перестают проглатывать `OperationCanceledException`.
- Markdig pipeline остаётся в `NewsHtmlRenderer`; Telegram-preparer применяется к финальному HTML после сборки
  всего сообщения. Snapshot-тесты текстов обновляются только при объяснимом изменении HTML.
- Прямой `Telegram.Bot` удаляется из Bastilia только после отдельной унификации updates/webhook, не в рамках
  первой версии общего пакета.

## Тестирование

Новые и перенесённые тесты не требуют реального Telegram:

- HTTP contract tests: точные `chat_id`, text, parse mode, preview, MessageId и отсутствие повторного запроса.
- Ошибки: chat not found, blocked, остальные 403, невалидный HTML/400, 401, 429 с `RetryAfter`, 5xx,
  сетевой сбой, timeout, caller cancellation и неожиданное исключение.
- Options/DI: Disabled, полные/частичные credentials, proxy, отсутствие секретов в логах, один default bot.
- Фабрика: null/пустой и совпадающий `botKey`, несовпадающий/неизвестный ключ с исключением до HTTP,
  получение обоих типов сервисов, отсутствие их прямой регистрации в DI и сохранение ключа через
  временный JoinRpg-адаптер.
- Чаты: точные параметры `getUpdates` без offset, фильтрация private/other updates, последний статус,
  дедупликация, fallback названия; `getChat`/`getChatMember`, права канала/группы, NotMember, Disabled,
  transport failure и cancellation.
- HTML: XSS, allowlist, ссылки, block/newline conversion, entities, вложенные теги, длина ровно 4096,
  превышение лимита, emoji/surrogate pairs и невозможность обрезанного тега/URL.
- Health: Healthy/Degraded/Unhealthy и отсутствие `ready` по умолчанию.
- JoinRpg: mapping `SendingResult`, учёт `RetryAfter` очередью и проброс cancellation.
- Bastilia: mapping `NewsSendResult`, ручной retry, cancellation и существующие message snapshots.
- NuGet: pack обоих пакетов, PublicAPI, отсутствие Telegram.Bot в API и проверка runtime/compile assets на
  тестовом потребителе.

При реализации запускаются соответствующие юнит-тестовые проекты, `dotnet build`, `dotnet format` и pack.
Тяжёлые IntegrationTest и обращения к настоящему Bot API для этой работы не нужны.

## Документация и совместимость

- Обновить `docs/nuget-packages.md`, `docs/structure.md` и матрицу публикации.
- README `Telegram.Interfaces` описывает контракты и фабрику по `botKey`; README `Telegram` — установку,
  конфигурацию, отправку, чаты/права, HTML, ошибки, retry ownership и ограничения discovery.
- CHANGELOG новых пакетов содержит первоначальное добавление; изменённые PrimitiveTypes и WebInfrastructure
  получают записи о новом API/deprecated API и поведении. Все временные адаптеры перечисляются с отметкой
  Obsolete и целевой заменой, чтобы следующая итерация удалила их явно.
- Публичные API новых пакетов начинаются в `PublicAPI.Unshipped.txt`.
- Старый Telegram-проект нельзя объявить packable до удаления ссылок на непубликуемые проекты.

## Решения, оставленные исполнителю

Это не вопросы к пользователю и не изменение архитектуры:

- точные имена DTO и форма discriminated union в соответствии с соседним кодом;
- внутренние lifetimes и детали named `HttpClient`/options;
- конкретный DOM-алгоритм безопасного сокращения и pooling sanitizer;
- точные файлы в непубликуемом JoinRpg identity/integration слое для Login Widget;
- последовательность небольших PR при условии сохранения описанных границ и поведения.
