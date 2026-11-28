# Проверка доступа бота к рекламным Telegram-каналам на /admin/advertisement

## Зачем

На странице `/admin/advertisement` в таблице каналов не видно, может ли бот реально постить
в канал: бота могли выгнать из канала или снять право «публиковать сообщения», и это
обнаружится только когда джоба рекламы упадёт. Добавляем колонку «Есть доступ», которая
при открытии страницы проверяет каждый канал через Telegram Bot API.

Существующий `TelegramBotChatsService.GetBotChats` (через `GetUpdates`/`my_chat_member`)
для этого не подходит: он видит только события за последние ~24 часа.

## Подходы

Рассматривались три способа проверки (Telegram Bot API):

1. **`getChatMember(chatId, botId)`** — статус и права самого бота: `status` +
   `can_post_messages` для канала. Read-only, без шума, точно отвечает на вопрос
   «может ли бот постить». **Выбран этот.**
2. `getChat(chatId)` — подтверждает только членство бота; если у бота-админа сняли право
   постинга, результат ложноположительный.
3. Реальный `sendMessage` + `deleteMessage` — 100% проверка, но подписчики канала увидят
   сообщение. Не годится для автоматической проверки при открытии страницы.

## Что делаем

### Сервисный слой: IChannelControlService + фабрика

По образцу `IAdvSenderFactory`/`AdvSenderFactory` (`src/JoinRpg.Services.Advertisement/Sending`),
которая по `PostingChannelInfo.Settings` строит отправителя под конкретный вид канала:

- `IChannelControlService` (в `JoinRpg.Services.Interfaces`, рядом с `ITelegramBotChatsService`):
  `Task<ChannelAccess> CheckAccess(CancellationToken ct)`.
- `ChannelAccess` — record: `ChannelAccessStatus Status` + `string? Reason`.
  Статусы: `HasAccess`, `NotMember` (бота нет в чате), `NoPostingRights` (бот есть, но
  `can_post_messages = false`), `Unknown` (сеть/таймаут/неожиданный ответ API).
- `IChannelControlServiceFactory` с методом `IChannelControlService? Create(PostingChannelSettings settings)` —
  знает, что для `TelegramChannelSettings` создаётся `TelegramChannelControlService`;
  для неподдерживаемого вида канала возвращает null.
- `TelegramChannelControlService` — в `JoinRpg.Common.Telegram`, рядом с `TelegramBotChatsService`;
  сам HTTP к Telegram не делает, а делегирует в `ITelegramBotChatsService`, куда добавляется
  метод `Task<ChannelAccess> CheckChannelAccess(TelegramChatId chatId, CancellationToken ct)`
  (так `TelegramBotClient` остаётся internal в `JoinRpg.Common.Telegram`).
  `StubTelegramBotChatsService` возвращает `Unknown`.
- `ChannelControlServiceFactory` — в `JoinRpg.Services.Impl` (решение @leotsarev: не в
  `JoinRpg.Common.Telegram`), регистрируется в DI-регистрации этого проекта; знает про все
  виды каналов и строит нужный control service из абстракций сервисного слоя.

### Web API

- `PostingChannelController.CheckAccess(PostingChannelId channelId)` (GET, `[AdminAuthorize]`) →
  `ChannelAccessDto(string Status, string? Reason)`. Эндпоинт per-channel: клиент передаёт
  id канала рекламы (не chatId — настройки сервер достаёт сам из репозитория).
- `PostingChannelViewService`: загружает канал, `factory.Create(channel.Settings)` →
  `CheckAccess()`; фабрика вернула null → `Unknown` с причиной «вид канала не поддерживается».
- `IPostingChannelClient.CheckAccess(PostingChannelId channelId)` + реализация в
  `PostingChannelHttpClient`.

### UI: независимый компонент в каждой строке

- Новый компонент `ChannelAccessBadge.razor` в `JoinRpg.Web.AdminTools/Advertisement`:
  принимает `PostingChannelInfo Channel`, в `OnInitializedAsync` сам вызывает
  `IPostingChannelClient.CheckAccess(Channel.ChannelId)` и хранит своё состояние.
  Начальное состояние — JoinBadge «Проверяется…»; дальше:
  - `HasAccess` → JoinBadge (success) «Доступ есть»
  - `NotMember` / `NoPostingRights` → JoinBadge (danger) «Нет доступа», причина в tooltip
  - `Unknown` / ошибка запроса → JoinBadge (warning) «Ошибка проверки»
- `AdvertisementChannelsGrid.razor`: новая колонка «Есть доступ», в ячейке —
  `<ChannelAccessBadge Channel="channel" />`. Строки проверяются независимо и в произвольном
  порядке, один медленный канал не блокирует остальные.
- `AdvertisementDashboard.cshtml`: у `AdvertisementChannelsGrid` render-mode
  `Static` → `WebAssemblyPrerendered` (иначе компоненты в строках не смогут ходить на сервер).
  Цена: N строк = N запросов к `/webapi/PostingChannel/CheckAccess`; для админской страницы
  с несколькими каналами это приемлемо.

## Тесты

- `TelegramBotChatsServiceTest`: маппинг ответов `getChatMember` в статусы `ChannelAccess`
  (мок HTTP-хендлера, как в `HealthCheckTelegramTest`).
- `PostingChannelViewServiceTest`: CheckAccess для Telegram-канала, неизвестный канал,
  неподдерживаемый вид настроек (фабрика вернула null).

## Не входит

- Реальная проверка постингом (`sendMessage`) — отдельная кнопка, если понадобится.
- Кэширование результата — проверка живёт только на открытие страницы.
- Batch-эндпоинт — сознательно заменён на независимые per-row компоненты (решение @leotsarev).
