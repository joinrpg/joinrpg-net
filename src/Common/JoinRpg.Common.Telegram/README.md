# JoinRpg.Common.Telegram

Нейтральная интеграция с Telegram Bot API: отправка сообщений, получение информации о боте,
поиск недавних чатов и проверка доступа. Используется библиотека
[Telegram.Bot](https://github.com/TelegramBots/Telegram.Bot), но её типы не входят в публичные контракты.

## Подключение и настройки

Зарегистрируйте сервисы и привяжите `TelegramBotOptions` к секции `Telegram`:

```csharp
services.AddJoinRpgTelegram(builder.Configuration);
```

```json
"Telegram": {
  "BotId": 123456,
  "BotSecret": "bot-secret",
  "BotKey": "default",
  "Enabled": true,
  "Proxy": {
    "Address": "socks5://proxy.example.com:1080",
    "Username": "",
    "Password": ""
  }
}
```

| Параметр | Обязателен | Описание |
|---|---|---|
| `BotId` | при включённой интеграции | Numeric id бота, первая часть токена (`{BotId}:{BotSecret}`). |
| `BotSecret` | при включённой интеграции | Секретная часть токена бота, выданная BotFather. |
| `BotKey` | нет | Ключ настроенного default-бота для именованного доступа через фабрику. |
| `Enabled` | нет | `false` отключает интеграцию, `true` требует оба credential. Если не задано, полностью заданные credentials включают интеграцию, полностью отсутствующие — отключают, частичные дают ошибку конфигурации. |
| `Proxy` | нет | Настройки proxy для исходящих запросов к Telegram Bot API. Если не задано — используется прямое подключение. |

## Основные контракты

`ITelegramServiceFactory` возвращает `ITelegramSender`, `ITelegramBotInfoProvider` и `ITelegramChatService`.
`null` или пустой `botKey` означает default-бота; непустой ключ должен совпадать с `Telegram:BotKey`,
иначе фабрика выбрасывает `ArgumentException`.

`ITelegramSender.SendAsync` принимает `TelegramOutgoingMessage` и возвращает отдельные результаты Success,
Disabled или Failure с классификацией ошибки и optional `RetryAfter`. Отключённый сервис не выполняет HTTP-запрос.
Для HTML вызовите `ITelegramHtmlPreparer.Prepare` над финальным сообщением до отправки: sender не выполняет
скрытую очистку или сокращение текста.

`ITelegramChatService.GetRecentChatsAsync` возвращает только недавно обнаруженные чаты из окна updates Telegram
(около 24 часов), а не полную историю. `CheckAccessAsync` проверяет текущий доступ бота к конкретному чату.

## Proxy

Если Telegram Bot API недоступен напрямую, можно направить трафик бота через HTTP или SOCKS5 proxy —
секция `Telegram:Proxy` (класс `TelegramProxyOptions`).

| Параметр | Обязателен | Описание |
|---|---|---|
| `Address` | да (если секция `Proxy` задана) | Адрес proxy в виде URI. Схема определяет тип proxy: `http://host:port` — HTTP-proxy, `socks5://host:port` (или `socks4://`) — SOCKS-proxy. |
| `Username` | нет | Логин для аутентификации на proxy. |
| `Password` | нет | Пароль для аутентификации на proxy (используется только если задан `Username`). |

`AddJoinRpgTelegram` настраивает named `HttpClient` и primary handler через `TelegramHttpClientFactory`.
Создавать `TelegramBotClient` или передавать proxy в него вручную не требуется.

## Health check

`TelegramHealthCheck` находится в `JoinRpg.Common.WebInfrastructure` и регистрируется отдельно через
`AddJoinRpgTelegramHealthCheck()` под именем `"Telegram client"`. Он вызывает `GetMeAsync` через
`ITelegramServiceFactory`: `Degraded`, если Telegram выключен, `Healthy` — если бот отвечает, `Unhealthy` —
при ошибке Bot API или транспорта. Тег `ready` не добавляется.

## Telegram Login Widget в JoinRpg

Login Widget не входит в этот пакет. `TelegramLoginValidator`, `TelegramAuthorizationResult` и
`TelegramLoginWidgetOptions` находятся в `Joinrpg.Web.Identity/Telegram`; их `BotName`, `BotId`, `BotSecret`
и `AllowedTimeOffset` привязываются к секции `Telegram` в `JoinRpg.Portal`.
