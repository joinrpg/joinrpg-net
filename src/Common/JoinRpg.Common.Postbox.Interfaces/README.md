# JoinRpg.Common.Postbox.Interfaces

Контракты отправки писем через [Yandex Cloud Postbox](https://yandex.cloud/ru/docs/postbox/) без зависимости от
AWS SDK: `IPostboxSender`, письмо `PostboxMessage`, адрес с именем `PostboxAddress` и настройки `PostboxOptions`.
Реализация и DI-регистрация находятся в пакете `JoinRpg.Common.Postbox`.

Нужен `net11.0`. Все типы находятся в namespace `JoinRpg.Common.Postbox`; `Email` и `SendingResult` берутся из
`JoinRpg.Common.PrimitiveTypes`.

## Установка

Для приложения обычно достаточно установить реализацию — контракты подключатся транзитивно:

```
dotnet add package JoinRpg.Common.Postbox
```

Если библиотеке нужны только контракты (например, она собирает письма или подменяет отправку в тестах):

```
dotnet add package JoinRpg.Common.Postbox.Interfaces
```

## Пример

```csharp
using JoinRpg.Common.Postbox;
using JoinRpg.Common.PrimitiveTypes; // Email, SendingResult

SendingResult result = await postboxSender.SendAsync(
    new PostboxMessage
    {
        To = new Email("player@example.com"),
        From = new PostboxAddress("Мастер", new Email("noreply@example.com")),
        ReplyTo = new PostboxAddress("Мастер", new Email("master@example.com")),
        Subject = "Заявка принята",
        Text = "Ваша заявка принята.",
        Html = "<p>Ваша заявка принята.</p>",
    },
    cancellationToken);
```

Результаты, ошибки и настройки описаны в README пакета `JoinRpg.Common.Postbox`.
