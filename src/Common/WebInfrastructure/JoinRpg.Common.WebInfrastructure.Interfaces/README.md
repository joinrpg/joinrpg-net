# JoinRpg.Common.WebInfrastructure.Interfaces

Контракты общей веб-инфраструктуры Joinrpg — лёгкая зависимость для проектов, которые объявляют
джобы или работают с файловым/S3-хранилищем, но не должны тянуть весь пакет
`JoinRpg.Common.WebInfrastructure` (Serilog, OpenTelemetry, EF Core, AWS SDK).

```
dotnet add package JoinRpg.Common.WebInfrastructure.Interfaces
```

Нужен net11.0. Джобы — в `JoinRpg.Common.WebInfrastructure.Job`, файловое хранилище —
в `JoinRpg.Common.WebInfrastructure.Files` и `JoinRpg.Common.WebInfrastructure.S3`.

## Джоба и регистрация

```csharp
using JoinRpg.Common.WebInfrastructure.Job;

[JobDelay(9)] // опционально: сдвиг планового запуска от полуночи UTC, в часах
class AdvertisementJob : IJob
{
    public Task RunOnce(CancellationToken cancellationToken) { /* ... */ }
}

services.AddJob<AdvertisementJob>();
```

`AddJob` регистрирует сам класс, раннер (создаётся фабрикой `IJobRunnerFactory`, реализация —
в WebInfrastructure) и маркер `RegisteredJob`. Планировщик (полночь UTC, at-most-once в сутки,
журнал через `IJobRepository`) — `AddMidnightJobs` из пакета `JoinRpg.Common.WebInfrastructure`, его вызывает `AddJoinWebPlatform`:
он сам находит все зарегистрированные джобы по маркерам при старте, порядок вызовов `AddJob`
не важен.

Джоба обязана быть идемпотентной: если она вчера не отработала, сегодня должна доделать за вчера.
Выключение конфигом — секция `DailyJobs:Disabled` (короткое или полное имя класса), см.
`JobsOptions`.

## Бесконечная джоба

Фоновая работа на всё время жизни хоста (очередь, опрос, метрики) — без своего `BackgroundService`:

```csharp
class QueueWorker : IContinuousJob
{
    public async Task ExecuteAsync(CancellationToken stoppingToken) { /* цикл до отмены */ }
}

services.AddContinuousJob<QueueWorker>();
```

Джоба — синглтон; запускается на каждой реплике после старта приложения, без журнала и имперсонации.
Хост (`AddContinuousJobs`) — в пакете `JoinRpg.Common.WebInfrastructure`, подключается `AddJoinWebPlatform`;
исключение джобы он логирует как Critical и не роняет приложение; упавшая джоба больше не запускается.
Конфигом (`DailyJobs:Disabled`) бесконечные джобы не выключаются — выключатель, если нужен, джоба читает сама.

## HTML-санитайзеры (HtmlSanitize)

Контракты одноразовых HTML-санитайзеров: `IJoinHtmlSanitizer` (`Sanitize` + `IDisposable`) и три
профиля — `IJoinSimpleHtmlSanitizer` (пропускает безопасное форматирование), `IJoinRemoveAllHtmlSanitizer`
(выкидывает всю разметку), `IJoinTelegramHtmlSanitizer` (устаревший: только inline-разметка для Telegram).
Реализация поверх пула (`Microsoft.Extensions.ObjectPool`) и регистрация `AddJoinHtmlSanitizers()` —
в пакете `JoinRpg.Common.WebInfrastructure`; `Dispose` возвращает экземпляр в пул.
Для Telegram используйте `ITelegramHtmlPreparer` из пакета `JoinRpg.Common.Telegram`: он дополнительно
нормализует переносы и безопасно сокращает финальный HTML.

Временно для статических вызовов есть `JoinHtmlSanitizerLocator` (Obsolete — уберём, когда рендеринг
markdown переведут на DI).

## Файловое/S3-хранилище (Files, S3)

Контракты работы с файлами: `IFileDownloader` (скачивание по URL в поток с лимитом размера,
бросает `FileDownloadException`), `IFileS3Uploader` (загрузка потока в бакет с ретраями) и опции
`S3StorageOptions` (endpoint, ключи, бакет, публичный базовый адрес). Реализация и регистрация
`AddJoinS3Storage()` — в пакете `JoinRpg.Common.WebInfrastructure`.

## Типы

- `IJob` + `JobDelayAttribute` — контракт джобы.
- `AddJob<TJob>()` — регистрация.
- `IJobRunner` — запуск джобы в переданном scope под имперсонацией (для админской страницы и тестов); реализация раннера — в `JoinRpg.Common.WebInfrastructure`.
- `IJobRunnerFactory` — фабрика раннеров; реализацию регистрирует `AddMidnightJobs`.
- `IJobImpersonator` — под кем выполняются джобы; реализует хост-приложение (в Joinrpg Portal — робот-администратор), без неё имперсонация пустая.
- `IContinuousJob` + `AddContinuousJob<TJob>()` + `RegisteredContinuousJob` — бесконечная джоба, регистрация и маркер.
- `IJobRepository` + `JobId` — журнал «один запуск в сутки» (уникальный индекс JobName + DayOfRun).
- `JobsOptions` + `RegisteredJob` — настройка `DailyJobs:Disabled` и маркер зарегистрированной джобы.

Как это устроено целиком — [ADR002](https://github.com/joinrpg/joinrpg-net/blob/master/docs/adr002-dailyjobs.md).
