# JoinRpg.Common.Postbox

Отправка готовых писем через [Yandex Cloud Postbox](https://yandex.cloud/ru/docs/postbox/). Пакет учитывает его
особенности: отключает контрольные суммы AWS SDK, которые Postbox не поддерживает, берёт в кавычки имя
отправителя со спецсимволами и распознаёт отказ по адресу получателя.

Контракты находятся в `JoinRpg.Common.Postbox.Interfaces`. Нужен `net11.0`. Пакет использует
`AWSSDK.SimpleEmailV2` в runtime, но не передаёт его compile assets потребителю.

## Установка и регистрация

```
dotnet add package JoinRpg.Common.Postbox
```

```csharp
using JoinRpg.Common.Postbox;

services.AddLogging();
services.AddJoinRpgPostbox(builder.Configuration);
```

`AddJoinRpgPostbox` регистрирует `IPostboxSender` и привязывает `PostboxOptions` к секции `Postbox`:

```json
{
  "Postbox": {
    "Endpoint": "https://postbox.cloud.yandex.net",
    "AccessKey": "replace-with-access-key",
    "SecretKey": "replace-with-secret-key",
    "Enabled": true
  }
}
```

| Параметр | Обязателен | Описание |
|---|---|---|
| `Endpoint` | при включённой отправке | Адрес API. |
| `AccessKey` | при включённой отправке | Идентификатор статического ключа доступа сервисного аккаунта. |
| `SecretKey` | при включённой отправке | Секретная часть ключа. |
| `Enabled` | нет | По умолчанию `true`. `false` отключает отправку: письма не уходят, ключи не нужны. |

Если отправка включена, а обязательный параметр пуст, приложение не запустится. Чтобы среда разработки не
писала настоящим людям, задайте в ней `Enabled: false`.

## Отправка

```csharp
using JoinRpg.Common.Postbox;
using JoinRpg.Common.PrimitiveTypes; // Email, SendingResult

SendingResult result = await postboxSender.SendAsync(
    new PostboxMessage
    {
        To = new Email("player@example.com"),
        From = new PostboxAddress("Мастер", new Email("noreply@example.com")),
        Subject = "Заявка принята",
        Text = "Ваша заявка принята.",
        Html = "<p>Ваша заявка принята.</p>",
    },
    cancellationToken);
```

Адрес отправителя или его домен должен быть подтверждён в Postbox. `ReplyTo` необязателен.

| Результат | Когда |
|---|---|
| `Success` | Postbox принял письмо. |
| `CommonFailure` | Postbox ответил ошибкой `LimitExceededException` (превышен лимит). Письмо не виновато: сделать паузу и повторить. |
| `PermanentUserFailure` | Postbox отверг адрес получателя, повторять бессмысленно. |
| `Skipped` | Отправка выключена, запроса не было. |

Остальные ошибки (сеть, неверные ключи, неподтверждённый отправитель) пишутся в лог и пробрасываются. Среди них
есть типы AWS SDK, которые при компиляции не видны, поэтому ловите `Exception`. Отмена приходит как
`OperationCanceledException`.

## Ограничения

- Одно письмо — один получатель, без вложений, копий и шаблонов.
- Очереди нет: пауза и повторы по результату — дело приложения.
- В логи попадают адреса, а при ошибке — и тема письма.
