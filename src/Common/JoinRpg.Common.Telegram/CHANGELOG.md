# Изменения JoinRpg.Common.Telegram

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

## 2026.10.0 — 2026-12-27

### Добавлено
- `ITelegramBotInfoProvider.GetChatAsync` по id или username: название, тип чата и включены ли темы форума (`is_forum`). ([#6506](https://github.com/joinrpg/joinrpg-net/issues/6506))
- `ITelegramSender` передаёт тему из `TelegramOutgoingMessage.Target.MessageThreadId` в `sendMessage` как `message_thread_id` — сообщение уходит в указанную тему форума. ([#6493](https://github.com/joinrpg/joinrpg-net/issues/6493))
- `AddJoinRpgTelegram`: proxy можно задать корневой секцией `OutboundProxy` (`Address`, `Username`, `Password`) — при непустом `Address` она целиком заменяет `Telegram:Proxy`. Без неё поведение прежнее. ([#6673](https://github.com/joinrpg/joinrpg-net/issues/6673))

### Изменено
- `ITelegramHtmlPreparer` заменяет блочные теги текстом: пункты списков получают маркер «• » или номер (с учётом `start`), абзацы, списки и другие блоки отделяются пустой строкой, `<br />\n` от Markdig не даёт двойного переноса, больше одной пустой строки подряд схлопывается (кроме `pre`). Вывод для HTML с блоками изменился: заплатки вида `Replace("</p>", "</p>\n")` больше не нужны. Переход: убрать собственную подготовку блоков перед `Prepare` — маркеры, вставленные внутрь `li`, задвоятся. ([#6529](https://github.com/joinrpg/joinrpg-net/issues/6529))

### Исправлено
- Логин и пароль, вписанные прямо в адрес proxy (`http://user:password@host`), больше не попадают в лог. ([#6673](https://github.com/joinrpg/joinrpg-net/issues/6673))

## 2026.9.919 — 2026-12-17

Видимых изменений нет.

## 2026.9.911 — 2026-12-16

### Ломающие изменения
- Зависимость Telegram.Bot обновлена до 22.10.5.2 и объявлена точной версией `[22.10.5.2]`: Telegram.Bot ломает бинарную совместимость в патч-версиях, и другая его версия у потребителя давала `MissingMethodException` в runtime, теперь рассинхрон видно при restore (NU1608/NU1605). Переход: если Telegram.Bot подключён напрямую — поднять его ровно до 22.10.5.2 (в 22.10.5 изменились `GetMe` и `SendMessage`, собственный код может потребовать правок) и снять закрепление версии и dependabot ignore; если сам Telegram.Bot не используется — убрать ссылку на него. ([#6478](https://github.com/joinrpg/joinrpg-net/issues/6478))

### Исправлено
- `ITelegramHtmlPreparer` считает лимит 4096 в UTF-16 code units, как Telegram, а не в code points. Раньше текст с эмодзи мог пройти preparer, а Telegram отклонял его с `message is too long` (#6479).

## 2026.9.895 — 2026-12-15

Видимых изменений нет.

## 2026.9.884 — 2026-12-11

### Добавлено
- Первый выпуск: `AddJoinRpgTelegram`, фабрика одного default-бота по `botKey`, отправка без собственного retry, bot info, discovery и проверка доступа чатов, явная подготовка Telegram HTML, HTTP/SOCKS proxy, логи и метрики.
- В DI регистрируются только `ITelegramServiceFactory` и `ITelegramHtmlPreparer`; sender и bot info создаёт фабрика, поэтому выбор бота по `botKey` нельзя обойти прямым внедрением.
- Runtime-зависимость Telegram.Bot сохранена, но её compile assets не передаются потребителям; публичный API использует только нейтральные контракты.

### Изменено
- `TelegramBotOptions` и `TelegramProxyOptions` перенесены в `JoinRpg.Common.Telegram.Interfaces`, чтобы прикладные потребители могли использовать нейтральную конфигурацию без ссылки на реализацию.
