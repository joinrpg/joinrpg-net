# Изменения JoinRpg.Common.Telegram.Interfaces

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

### Добавлено
- Первый выпуск: нейтральные контракты фабрики по `botKey`, отправки сообщений, bot info, discovery и проверки доступа чатов, явной подготовки HTML; структурные результаты и ошибки с `RetryAfter`, без типов Telegram.Bot.
- Нейтральные `TelegramBotOptions`/`TelegramProxyOptions` и общий `TelegramDiagnostics.MeterName`, доступный потребителям телеметрии без ссылки на реализацию.
