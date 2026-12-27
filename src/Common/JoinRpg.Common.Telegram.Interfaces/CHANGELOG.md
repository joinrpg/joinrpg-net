# Изменения JoinRpg.Common.Telegram.Interfaces

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

## 2026.10.0 — 2026-12-27

### Ломающие изменения
- `ITelegramBotInfoProvider`: новые методы `GetChatAsync(TelegramChatId)` и `GetChatAsync(string username)` — сведения о чате (`getChat`) с результатом `TelegramChatInfoResult`. Переход: собственные реализации `ITelegramBotInfoProvider` (например, тестовые фейки) должны реализовать оба метода; код, который только вызывает интерфейс, не затронут. ([#6506](https://github.com/joinrpg/joinrpg-net/issues/6506))
- `TelegramOutgoingMessage`: первый параметр `ChatId` (`TelegramChatId`) заменён на `Target` (`TelegramSendTarget` — чат и необязательная тема форума супергруппы), чтобы отправлять в тему форума. Переход: обновить вместе с `JoinRpg.Common.Telegram` той же версии (иначе `MissingMethodException` при отправке) и пересобрать код; вызовы с `TelegramChatId` собираются без правок благодаря неявному преобразованию, чтение `message.ChatId` заменить на `message.Target.ChatId`. ([#6493](https://github.com/joinrpg/joinrpg-net/issues/6493))

### Изменено
- Документация `ITelegramHtmlPreparer.Prepare` описывает замену блочных тегов: пустые строки между абзацами и списками, маркеры пунктов, `<br>` как перенос. ([#6529](https://github.com/joinrpg/joinrpg-net/issues/6529))

## 2026.9.919 — 2026-12-17

Видимых изменений нет.

## 2026.9.911 — 2026-12-16

### Изменено
- В документации `ITelegramHtmlPreparer.Prepare` указано, что лимит 4096 считается в UTF-16 code units, как в Telegram (#6479).

## 2026.9.895 — 2026-12-15

Видимых изменений нет.

## 2026.9.884 — 2026-12-11

### Добавлено
- Первый выпуск: нейтральные контракты фабрики по типизированному ключу `TelegramBotKey`, отправки сообщений (`ITelegramSender`), сведений о боте и его чатах (`ITelegramBotInfoProvider`: `getMe`, discovery, проверка доступа), явной подготовки HTML; результаты — closed-иерархии, ошибки с `RetryAfter`, без типов Telegram.Bot. Идентификатор бота — `TelegramChatId` из PrimitiveTypes.
- Нейтральные `TelegramBotOptions`/`TelegramProxyOptions` и общий `TelegramDiagnostics.MeterName`, доступный потребителям телеметрии без ссылки на реализацию.
- XML-документация ко всем публичным типам и членам: что возвращает каждый метод, когда результат `Disabled` или `Failed`, какие ограничения у Bot API.
