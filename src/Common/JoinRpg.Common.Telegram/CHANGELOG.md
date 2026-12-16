# Изменения JoinRpg.Common.Telegram

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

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
