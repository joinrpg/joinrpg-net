# Изменения JoinRpg.Common.Telegram.Interfaces

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

### Добавлено
- Первый выпуск: нейтральные контракты фабрики по `botKey`, отправки сообщений (`ITelegramSender`), сведений о боте и его чатах (`ITelegramBotInfoProvider`: `getMe`, discovery, проверка доступа), явной подготовки HTML; структурные результаты и ошибки с `RetryAfter`, без типов Telegram.Bot.
- Нейтральные `TelegramBotOptions`/`TelegramProxyOptions` и общий `TelegramDiagnostics.MeterName`, доступный потребителям телеметрии без ссылки на реализацию.
- XML-документация ко всем публичным типам и членам: что возвращает каждый метод, когда результат `Disabled` или `Failed`, какие ограничения у Bot API.
