# Изменения JoinRpg.Common.Telegram.Interfaces

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

### Добавлено
- Первый выпуск: нейтральные контракты фабрики по типизированному ключу `TelegramBotKey`, отправки сообщений (`ITelegramSender`), сведений о боте и его чатах (`ITelegramBotInfoProvider`: `getMe`, discovery, проверка доступа), явной подготовки HTML; результаты — closed-иерархии, ошибки с `RetryAfter`, без типов Telegram.Bot. Идентификатор бота — `TelegramChatId` из PrimitiveTypes.
- Нейтральные `TelegramBotOptions`/`TelegramProxyOptions` и общий `TelegramDiagnostics.MeterName`, доступный потребителям телеметрии без ссылки на реализацию.
- XML-документация ко всем публичным типам и членам: что возвращает каждый метод, когда результат `Disabled` или `Failed`, какие ограничения у Bot API.
