# Изменения JoinRpg.Common.WebInfrastructure

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

## 2026.10.0 — 2026-12-27

### Ломающие изменения
- Удалён `SiteBannerOptions`, секция конфигурации `SiteBanner` больше не читается: баннеры joinrpg.ru теперь хранятся в БД. Переход: если баннер из конфигурации нужен, завести свой класс настроек и зарегистрировать его через `AddOptions<T>().BindConfiguration("SiteBanner")`. ([#6743](https://github.com/joinrpg/joinrpg-net/pull/6743))
- `AddJoinRpgAuthentication()` запрашивает ещё и scope `email`: в `IJoinUserLoginHandler.HandleLoginAsync` приходят claims `email` и `email_verified`. Переход: до обновления пакета разрешить scope `email` своему клиенту на id.joinrpg.ru (`/admin/oauthclients`), иначе вход перестанет работать. ([kogda-igra-net#89](https://github.com/joinrpg/kogda-igra-net/issues/89))

## 2026.9.919 — 2026-12-17

Видимых изменений нет.

## 2026.9.911 — 2026-12-16

### Изменено
- Зависимости пакета: `OpenTelemetry.Api` и `OpenTelemetry.Extensions.Hosting` 1.22.0, `OpenTelemetry.Exporter.Prometheus.AspNetCore` 1.22.0-beta.1 (версия экспортёра держится в паре с ядром, см. #5047). ([#6464](https://github.com/joinrpg/joinrpg-net/pull/6464))

## 2026.9.895 — 2026-12-15

Видимых изменений нет.

## 2026.9.884 — 2026-12-11

### Добавлено
- `AddContinuousJobs()`: хост бесконечных джоб из `AddContinuousJob<T>()` (пакет `JoinRpg.Common.WebInfrastructure.Interfaces`) — запускает их после старта приложения; исключение джобы логирует как Critical и не роняет хост. ([#6387](https://github.com/joinrpg/joinrpg-net/issues/6387))
- `AddJoinWebPlatform` регистрирует health check «Telegram client» через `ITelegramServiceFactory` и `GetMeAsync`: Healthy с username, Degraded при Disabled, Unhealthy при Failure; хост без `AddJoinRpgTelegram` получает Healthy («Not configured»). Тег `ready` не добавляется.
- `AddJoinOpenTelemetry()` экспортирует meter `JoinRpg.Common.Telegram`, используя общий `TelegramDiagnostics.MeterName` из Telegram.Interfaces.

### Изменено
- Регистрация `IJoinTelegramHtmlSanitizer` сохранена для совместимости, но сам контракт помечен устаревшим: для подготовки Telegram HTML использовать `ITelegramHtmlPreparer` из `JoinRpg.Common.Telegram`; старый адаптер будет удалён следующей итерацией.
- `AddJoinWebPlatform` сам вызывает `AddMidnightJobs()` и `AddContinuousJobs()`: джобы модулей больше не выключаются молча из-за забытого вызова в хосте. Явный вызов из хоста теперь не нужен; повторный `AddMidnightJobs()` ничего не делает (раньше задвоил бы список `DailyJobs:Disabled`). ([#6387](https://github.com/joinrpg/joinrpg-net/issues/6387))
- `AddMidnightJobs()` регистрирует пустой `IJobImpersonator` через `TryAdd`: хост без своей имперсонации получает джобы без пользователя, своя реализация хоста её перекрывает. ([#6387](https://github.com/joinrpg/joinrpg-net/issues/6387))
- Новая прямая зависимость пакета: `Microsoft.Bcl.Cryptography` 11.0.1. Раньше пакет приходил транзитивно (через `Microsoft.IdentityModel.Tokens`) в уязвимой версии 10.0.2 (CVE-2026-128145), теперь потребители получают исправленную без своего пина. ([#6433](https://github.com/joinrpg/joinrpg-net/pull/6433))

## 2026.9.786 — 2026-11-25

### Добавлено
- `AddJoinS3Storage()` (вызывается автоматически из `AddJoinWebPlatform`): S3-хранилище файлов — синглтон `IAmazonS3` (AWS SDK, совместим с Яндекс Object Storage), загрузка `IFileS3Uploader` с ретраями (до 3 повторов при `AmazonS3Exception`), скачивание по URL `IFileDownloader` (именованный `HttpClient` с таймаутом 10 с, лимит размера — параметр вызова) и health check «S3 storage». Настройки — `S3StorageOptions` (секция `S3BlobStorage`). Контракты — в `JoinRpg.Common.WebInfrastructure.Interfaces`. Новая зависимость пакета: `AWSSDK.S3`.
- Health check «S3 storage»: при заполненных настройках проверяет доступность бакета (`GetBucketLocation`) и исход последней реальной загрузки (права на запись); при незаполненных настройках отвечает Healthy («Not configured») — хосты без S3 не получают деградацию `/health`.

## 2026.9.760 — 2026-11-22

### Добавлено
- `AddJoinAnonymousRateLimiter(configuration)` + `UseJoinAnonymousRateLimiter()`: глобальный concurrency-лимитер анонимных запросов — сверх лимита анонимный запрос получает быстрый 429 до обращения к БД, авторизованные (включая аутентификацию через политики, например JWT) не лимитируются; один общий бакет на реплику, лимит — `AnonymousRateLimit:PermitLimit` (по умолчанию 10). Middleware ставить после `UseAuthentication()`/`UseAuthorization()`: principal из политик появляется только в `AuthorizationMiddleware`. ([#6232](https://github.com/joinrpg/joinrpg-net/issues/6232))
- `AddLeaderElectedHostedService<TService>(configuration, lockKey = null)`: выбор лидера из N реплик через PostgreSQL advisory lock (`pg_try_advisory_lock`) в существующей БД Data Protection (`ConnectionStrings:DataProtection` по умолчанию; отдельная база и миграции не нужны). Перегрузка над `WebApplicationBuilder` конфигурацию берёт из builder'а. Ключ лока — строка (кодируется стабильным SHA-256-хешем в `bigint`), по умолчанию — имя типа `TService`. Лидер держит выделенное непулинговое соединение и крутит `TService : ILeaderElectedService`; при смерти/потере лидера другая реплика подхватывает без ручного вмешательства. Снимает блокер `replicas: 1` для фоновых задач (например, Telegram long polling). ([#6220](https://github.com/joinrpg/joinrpg-net/issues/6220))
- `EfCoreMigrationExtensions.RegisterMigrator<TContext>()`: перегрузка для `WebApplicationBuilder` — регистрация мигратора БД одной строкой, конфигурация и окружение берутся из билдера. ([#6224](https://github.com/joinrpg/joinrpg-net/pull/6224))
- При логине claims из `connect/user_info` мёржатся в principal (best effort): ник, аватар и другие данные IdPortal доступны в `IJoinUserLoginHandler.HandleLoginAsync` без сервисных вызовов.

### Изменено
- Метрики rate limiting middleware (`Microsoft.AspNetCore.RateLimiting`: `active_leases`, `queued_requests`, `rejected`-запросы и др.) экспортируются в Prometheus вместе с прочими метриками `AddJoinOpenTelemetry`. ([#6232](https://github.com/joinrpg/joinrpg-net/issues/6232))
- `AddJoinOpenTelemetry`: экспортирует meter'ы `System.Net.Http` (исходящие HTTP-соединения: `open_connections`, `request.time_in_queue` — диагностика залипших соединений через прокси) и `System.Net.NameResolution` (длительность DNS-резолва).
- `MapJoinHealthChecks()`: health-endpoint'ы (`/health`, `/health/ready`, `/health/live`) несут метаданные `DisableRateLimiting` — зарегистрированный глобальный rate limiter (например, лимитер анонимных запросов в Portal) не отсекает k8s-пробы; без лимитера метаданные ни на что не влияют. ([#6232](https://github.com/joinrpg/joinrpg-net/issues/6232))
- `/robots.txt`: для `Baiduspider-render` (рендерящий бот Baidu, отдельный user-agent) добавлена своя группа с `Crawl-delay: 10` — замедление самого тяжёлого краулера; запреты из общей группы дублируются, поведение остальных ботов не меняется. ([#6231](https://github.com/joinrpg/joinrpg-net/pull/6231))
- `AddJoinDataProtection()` — health check БД ключей Data Protection (регистрируется через `AddJoinEfCoreDbContext`) по умолчанию помечается тегом `ready` и включается в readiness-пробу `/health/ready`. ([#6173](https://github.com/joinrpg/joinrpg-net/pull/6173))

### Исправлено
- `AddMidnightJobs()`: ошибки журнала DailyJobRuns, скоупа и конфигурации больше не роняют хост — джоба просто пропускает запуск; сбой записи о неуспехе после падения джобы (например, при недоступной БД) больше не маскирует исходную ошибку. ([#6217](https://github.com/joinrpg/joinrpg-net/pull/6217))

## 2026.9.668 — 2026-11-08

### Добавлено
- `AddJoinHtmlSanitizers()` (вызывается автоматически из `AddJoinWebPlatform`): transient-регистрации контрактов-санитайзеров из `JoinRpg.Common.WebInfrastructure.Interfaces` поверх пула `ObjectPool` — Dispose возвращает экземпляр в пул. Санитайзеры переехали из `JoinRpg.Markdown`. ([#6164](https://github.com/joinrpg/joinrpg-net/pull/6164))

### Исправлено
- Редирект http → https больше не срабатывает на WebSocket-апгрейдах за Traefik. Traefik шлёт для них `X-Forwarded-Proto: wss` ([traefik/traefik#6388](https://github.com/traefik/traefik/issues/6388)), редирект 307 рвал WebSocket-handshake (браузер редиректам в нём не следует) — интерактивный Blazor/SignalR за Traefik не работал с «Failed to start the transport 'WebSockets'». Схемы `wss`/`ws` нормализуются в `https`/`http` сразу после ForwardedHeaders.

## 2026.9.651 — 2026-11-07

### Ломающие изменения
- Удалены `IDailyJobRepository` и `JobId` из namespace `JoinRpg.Common.WebInfrastructure.DailyJob` (сам namespace исчез). Переход: подключить пакет `JoinRpg.Common.WebInfrastructure.Interfaces` и использовать `IJobRepository` и `JobId` из namespace `JoinRpg.Common.WebInfrastructure.Job`. ([#6020](https://github.com/joinrpg/joinrpg-net/pull/6021))
- Удалён `DbContextRegisterHelper.AddJoinEfCoreDbContext` из namespace `JoinRpg.Common.WebInfrastructure`. Переход: подключить пакет `JoinRpg.Common.EntityFrameworkCore` и вызывать `AddJoinEfCoreDbContext` из namespace `JoinRpg.Common.EntityFrameworkCore` (сигнатура не менялась). ([#6024](https://github.com/joinrpg/joinrpg-net/pull/6041))

### Добавлено
- `AddMidnightJobs()` — единый планировщик ежедневных джоб: находит все джобы, зарегистрированные через `AddJob<T>()` из пакета `JoinRpg.Common.WebInfrastructure.Interfaces`, и запускает каждую at-most-once в сутки (полночь UTC плюс `JobDelay`, настройка выключения — секция `DailyJobs`). Вместе с ним `BackgroundServiceActivity` (ActivitySource `BackgroundJobService`), источник активностей подключается `AddJoinOpenTelemetry` автоматически. ([#6020](https://github.com/joinrpg/joinrpg-net/pull/6021))

### Изменено
- Пакет зависит от `JoinRpg.Common.WebInfrastructure.Interfaces` — контракты джоб (`IJob`, `IJobRepository`, `IJobRunner`, `JobsOptions`, `AddJob`) выделены туда. ([#6020](https://github.com/joinrpg/joinrpg-net/pull/6021))
- Регистрация DbContext (`AddJoinEfCoreDbContext`) переехала в `JoinRpg.Common.EntityFrameworkCore`; зависимости `EntityFrameworkCore.Exceptions.PostgreSQL` и `AspNetCore.HealthChecks.NpgSql` больше не нужны. ([#6024](https://github.com/joinrpg/joinrpg-net/pull/6041))

## 2026.9.533 — 2026-10-29

### Ломающие изменения
- Миграция `JoinRpg.Dal.DataProtection.Migrations.Initial` стала `internal`. Переход: не ссылаться на неё — EF находит миграцию сам. ([#5960](https://github.com/joinrpg/joinrpg-net/pull/5960))

### Добавлено
- Пакет: CHANGELOG.md, лицензия MIT. ([#5948](https://github.com/joinrpg/joinrpg-net/pull/5948))

## 2026.9.438

### Изменено
- Зависимости `Microsoft.EntityFrameworkCore` и `Microsoft.AspNetCore.*.EntityFrameworkCore` — 10.0.14. ([#5868](https://github.com/joinrpg/joinrpg-net/pull/5868), [#5872](https://github.com/joinrpg/joinrpg-net/pull/5872))

## 2026.9.363

### Ломающие изменения
- `AddJoinWebPlatform`: редирект http → https и HSTS (вне Development), кроме `/health*` и `/metrics`. Переход: прокси передаёт `X-Forwarded-Proto`, или `HttpsRedirection:Enabled=false`. ([#5588](https://github.com/joinrpg/joinrpg-net/pull/5588))
- `AddJoinWebPlatform`: сам ставит `UseForwardedHeaders()` в начало конвейера. Переход: убрать свой вызов `app.UseForwardedHeaders()`. ([#5587](https://github.com/joinrpg/joinrpg-net/pull/5587))

### Добавлено
- `AddJoinWebPlatform` над `WebApplicationBuilder` (с Serilog). ([#5580](https://github.com/joinrpg/joinrpg-net/pull/5580))
- `JoinHttpsRedirectionOptions` (секция `HttpsRedirection`). ([#5588](https://github.com/joinrpg/joinrpg-net/pull/5588))
- `UseErrorPageReExecuteAsGet()`: страница ошибки при re-execute запрашивается методом GET. ([#5616](https://github.com/joinrpg/joinrpg-net/pull/5616))
- `ErrorSupportInfo.FromHttpContext()`: данные для техподдержки на странице ошибки. ([#5614](https://github.com/joinrpg/joinrpg-net/pull/5614))
- `AppVersionInfo`: версия, SHA и ссылка на коммит приложения. ([#5610](https://github.com/joinrpg/joinrpg-net/pull/5610), [#5614](https://github.com/joinrpg/joinrpg-net/pull/5614))
- Счётчик `joinrpg.http.requests.private_network` (meter `JoinRpg.WebInfrastructure`): запросы с внутренних адресов после ForwardedHeaders. ([#5587](https://github.com/joinrpg/joinrpg-net/pull/5587), [#5590](https://github.com/joinrpg/joinrpg-net/pull/5590))

### Изменено
- `AddJoinOpenTelemetry`: экспортирует meter'ы `JoinRpg` и `JoinRpg.WebInfrastructure`. ([#5587](https://github.com/joinrpg/joinrpg-net/pull/5587), [#5691](https://github.com/joinrpg/joinrpg-net/pull/5691))
- Зависимости OpenTelemetry — 1.20. ([#5719](https://github.com/joinrpg/joinrpg-net/pull/5719), [#5762](https://github.com/joinrpg/joinrpg-net/pull/5762))

Более ранние версии — [история коммитов](https://github.com/joinrpg/joinrpg-net/commits/master/src/Common/WebInfrastructure/JoinRpg.Common.WebInfrastructure).
