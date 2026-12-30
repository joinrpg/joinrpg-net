# JoinRpg.Common.WebInfrastructure

Общая веб-инфраструктура для ASP.NET Core приложений JoinRpg: логирование (Serilog), OpenTelemetry, Data Protection, кеширование, health checks, поддержка PostgreSQL, логин через id.joinrpg.ru, S3-хранилище файлов.

## Подключение

### 1. Регистрация сервисов (Program.cs)

Метод над `WebApplicationBuilder` регистрирует сервисы платформы и заодно подключает Serilog (`UseJoinSerilog`) с тем же именем приложения:

```csharp
builder.AddJoinWebPlatform(
    appName: "MyApp.Name",
    dataProtectionConnectionStringName: "DataProtection",
    telemetryServiceNames: ["MyApp.ActivitySourceName"]
);
```

Если у приложения одна база, ключи Data Protection можно хранить в его собственном DbContext — тогда отдельная строка подключения `DataProtection` не нужна. Контекст реализует `IDataProtectionKeyContext` (таблица `DataProtectionKeys` появится в его миграциях) и регистрируется как обычно через `AddJoinEfCoreDbContext`:

```csharp
builder.AddJoinWebPlatform<MyDbContext>(
    appName: "MyApp.Name",
    telemetryServiceNames: ["MyApp.ActivitySourceName"]
);
```

Если `WebApplicationBuilder` под рукой нет (класс `Startup`), есть те же методы над `IServiceCollection` — им конфигурацию и окружение передают явно, а Serilog подключают отдельно: `builder.Host.UseJoinSerilog("MyApp.Name")`.

Опционально — конфигурация имён хостов JoinRpg (нужна, если приложение использует `JoinRpgHostNamesOptions`):

```csharp
services.Configure<JoinRpgHostNamesOptions>(
    Configuration.GetSection("JoinRpgHostNames")
);
```

### 2. Подключение DbContext (если нужно)

Регистрация DbContext с PostgreSQL и health check — метод `AddJoinEfCoreDbContext` из пакета `JoinRpg.Common.EntityFrameworkCore` (namespace `JoinRpg.Common.EntityFrameworkCore`):

```csharp
using JoinRpg.Common.EntityFrameworkCore;

services.AddJoinEfCoreDbContext<MyDbContext>(
    Configuration, Environment,
    connectionStringName: "MyDatabase"
);
```

Для запуска миграций через `Joinrpg.Dal.Migrate`:

```csharp
services.RegisterMigrator<MyDbContext>(
    Configuration, Environment,
    connectionStringName: "MyDatabase"
);
```

### 3. Логин через id.joinrpg.ru (OpenIddict client)

Для сателлитных сайтов, авторизующих пользователей через id.joinrpg.ru (authorization code flow):

```csharp
services.AddJoinRpgAuthentication<MyDbContext>(Configuration);
services.AddScoped<IJoinUserLoginHandler, MyUserLoginHandler>();
```

`MyDbContext` — контекст, в котором OpenIddict хранит своё состояние (authorization/token records). В его `OnModelCreating` нужно вызвать `modelBuilder.UseOpenIddict()` (пакет `OpenIddict.EntityFrameworkCore`).

`IJoinUserLoginHandler` — приложение-специфичная часть логина: получив `UserIdentification` и внешний `ClaimsPrincipal` от id.joinrpg.ru, реализация должна создать/обновить локального пользователя и дополнить список `claims`, с которыми он будет залогинен по cookie-схеме:

```csharp
internal class MyUserLoginHandler(MyDbContext dbContext) : IJoinUserLoginHandler
{
    public async Task HandleLoginAsync(UserIdentification userId, ClaimsPrincipal externalPrincipal, List<Claim> claims, CancellationToken cancellationToken)
    {
        // найти/создать локального пользователя по userId, дополнить claims
    }
}
```

В pipeline замаппить эндпойнты `/login`, `/signin-joinrpg`, `/logout`:

```csharp
app.MapAuthEndpoints();
```

`/login` принимает `returnUrl` — локальный путь, на который пользователь попадёт после входа. Cookie-схема при заходе на закрытую страницу подставляет его сама. В ссылке «Войти» его нужно указать явно: `/login?returnUrl=%2Fgames%2F42`. Без `returnUrl` или с адресом другого сайта после входа откроется `/`.

Конфигурация (секция `JoinRpgOidc`). `Issuer` по умолчанию — `https://id.joinrpg.ru/`, указывать нужно только для отличного от прода окружения (dev/staging):

```json
{
  "JoinRpgOidc": {
    "ClientId": "my-app",
    "ClientSecret": "..."
  }
}
```

Параметр `state`, с которым пользователь уходит на id.joinrpg.ru и возвращается обратно, защищён ключами Data Protection. Если реплик несколько, ключи и имя приложения у них должны быть общими, а хранилище — переживать перезапуск: иначе вход, начатый на одной реплике или до перезапуска, не завершится. `AddJoinWebPlatform<TKeysContext>` и `AddJoinDataProtection<TContext>` хранят ключи в DbContext приложения, перегрузки с именем строки подключения — в отдельной базе. Если такой строки в конфигурации нет, ключи без предупреждения хранятся способом по умолчанию, и для нескольких реплик это не подходит. Отдельные сертификаты не нужны.

Пакет запрашивает scope `openid`, `profile` и `email`. Клиенту на id.joinrpg.ru (`/admin/oauthclients`) должны быть разрешены `profile` и `email`: без любого из них сервер отклонит запрос авторизации и войти не получится.

Благодаря scope `email` в principal есть claims `email` и `email_verified` (строка `true` или `false`). Прежде чем искать пользователя по почте, проверяйте `email_verified`. Как и остальные данные из `user_info` (см. ниже), при сбое запроса этих claims может не быть.

При логине всегда (best effort) дополнительно вызывается `{Issuer}connect/user_info` с access token, и все скалярные свойства ответа мёржатся как claims во внешний principal, передаваемый в `IJoinUserLoginHandler.HandleLoginAsync`. Сбой или таймаут (5 с) не прерывают логин — только warning в лог, principal остаётся исходным.

Получить id пользователя из текущего `ClaimsPrincipal`: `user.GetJoinrpgUserId()`.

### 4. Middleware pipeline

```csharp
// UseForwardedHeaders() вызывать не нужно — AddJoinWebPlatform сам ставит его в начало конвейера
app.UseOpenTelemetryPrometheusScrapingEndpoint();  // Эндпойнт /metrics
app.UseJoinRequestLogging();         // Логирование HTTP-запросов через Serilog

// ... остальной pipeline ...

app.MapJoinHealthChecks();           // Эндпойнты /health, /health/ready, /health/live
```

### 5. MVC/Razor Pages фильтры (опционально)

Для обогащения логов данными из MVC/Razor Pages контекста:

```csharp
options.Filters.Add<SerilogMvcFilter>();
options.Filters.Add<SerilogRazorPagesFilter>();
```

---

## Состав функционала

| Компонент | Класс/Метод | Описание |
|-----------|-------------|----------|
| **Логирование** | `UseJoinSerilog()`, `UseJoinRequestLogging()` | Serilog с обогащением (пользователь, трассировка, YC-уровни), JSON/text форматтеры, фильтрация health check запросов |
| **Data Protection** | `AddJoinDataProtection()` (вызывается из `AddJoinWebPlatform`) | Хранение ключей шифрования в PostgreSQL для работы в нескольких репликах: в отдельной базе или в DbContext приложения (`AddJoinDataProtection<T>()`) |
| **OpenTelemetry** | `AddJoinOpenTelemetry()` (вызывается из `AddJoinWebPlatform`) | Distributed tracing + метрики, Prometheus endpoint `/metrics`. Экспортируются meter'ы с именем приложения (`appName`), общий `JoinRpg`, `JoinRpg.WebInfrastructure`, `JoinRpg.Common.Telegram` и `Microsoft.AspNetCore.Hosting` |
| **Кеширование** | `PerRequestCache<K,V>`, `SingletonCache<K,V>` | Per-request scoped кеш и singleton-кеш с фабрикой значений |
| **Health Checks** | `MapJoinHealthChecks()` | Эндпойнты `/health` (полный), `/health/ready` (тег `ready`), `/health/live` (всегда OK) |
| **Telegram health check** | `AddJoinWebPlatform` | Проверка «Telegram client» через `ITelegramServiceFactory.GetBotInfo().GetMeAsync()`: Healthy с username, Degraded при Disabled, Unhealthy при Failure; без `AddJoinRpgTelegram` — Healthy («Not configured»). Тег `ready` не добавляется |
| **robots.txt** | `AddJoinRobotsTxt()` (вызывается из `AddJoinWebPlatform`) | `/robots.txt` первым middleware конвейера (до логирования). Настройки — секция `RobotsTxt`, см. ниже |
| **Forwarded Headers** | `ConfigureForwardedHeaders()` (вызывается из `AddJoinWebPlatform`) | Обработка X-Forwarded-Proto и X-Forwarded-For от reverse proxy первым middleware конвейера. Метрика `joinrpg.http.requests.private_network` (meter `JoinRpg.WebInfrastructure`) считает запросы с внутренних адресов — признак неправильной настройки. Теги для диагностики без логов: `forwarded`, `client.subnet` (/24 или /64), `xff.count` (0/1/2/3+), `xfp` (none/http/https/other), `host.kind` (ip/name/none), `scheme` (итоговая схема после ForwardedHeaders: http/https/other); как читать сочетания — в xml-doc `PrivateNetworkRequestMetrics` |
| **HTTPS** | вызывается из `AddJoinWebPlatform` | Редирект http → https (307, вне Development на порт 443) сразу после Forwarded Headers, кроме `/health*` и `/metrics`; HSTS вне Development (пока `max-age` 1 день). Перед редиректом схемы `wss`/`ws` (Traefik шлёт `X-Forwarded-Proto: wss` для WebSocket-апгрейдов, traefik/traefik#6388) нормализуются в `https`/`http` — иначе редирект рвёт WebSocket-handshake. Рубильник `HttpsRedirection:Enabled` (по умолчанию `true`; `HttpsRedirection__Enabled=false` в окружении отключает редирект и HSTS) |
| **DbContext** | `AddJoinEfCoreDbContext<T>()` | PostgreSQL + EntityFramework.Exceptions + health check для каждого контекста. Метод живёт в пакете `JoinRpg.Common.EntityFrameworkCore` (namespace `JoinRpg.Common.EntityFrameworkCore`) |
| **Ежедневные джобы** | `AddMidnightJobs()` (вызывается из `AddJoinWebPlatform`) | Единый планировщик: находит все джобы, зарегистрированные через `AddJob<T>()` из пакета `JoinRpg.Common.WebInfrastructure.Interfaces`, и запускает каждую at-most-once в сутки (полночь UTC плюс `JobDelay`; журнал — `IJobRepository`, выключение — секция `DailyJobs:Disabled`). Имперсонация по умолчанию пустая — хост перекрывает её своей реализацией `IJobImpersonator`. Активности — источник `BackgroundJobService`, подключается `AddJoinOpenTelemetry` автоматически |
| **Бесконечные джобы** | `AddContinuousJobs()` (вызывается из `AddJoinWebPlatform`) | Запускает после старта приложения все джобы, зарегистрированные через `AddContinuousJob<T>()` из пакета `JoinRpg.Common.WebInfrastructure.Interfaces` (очереди, опрос, метрики). Исключение джобы логируется как Critical и не роняет хост |
| **Лидер-выборка** | `AddLeaderElectedHostedService<T>()` | Крутит `TService : ILeaderElectedService` ровно на одной реплике из N через PostgreSQL advisory lock в существующей БД Data Protection. Снимает блокер `replicas: 1` для фоновых задач; подробности — раздел ниже |
| **Миграции** | `RegisterMigrator<T>()` | Регистрация DbContext + `IMigratorService` для применения миграций |
| **Логин через id.joinrpg.ru** | `AddJoinRpgAuthentication<T>()`, `MapAuthEndpoints()`, `IJoinUserLoginHandler` | OpenIddict client (authorization code flow), cookie-схема, эндпойнты `/login`, `/signin-joinrpg`, `/logout` |
| **Конфигурация хостов** | `JoinRpgHostNamesOptions` | Имена хостов всех сервисов JoinRpg (основной сайт, IdPortal, KogdaIgra, рейтинг) |
| **MVC фильтры** | `SerilogMvcFilter`, `SerilogRazorPagesFilter` | Обогащение логов данными из HTTP-контекста для MVC и Razor Pages |
| **HTML-санитайзеры** | `AddJoinHtmlSanitizers()` (вызывается из `AddJoinWebPlatform`) | Transient-регистрации `IJoinSimpleHtmlSanitizer`, `IJoinRemoveAllHtmlSanitizer` и устаревшего `IJoinTelegramHtmlSanitizer` (контракты — в пакете `JoinRpg.Common.WebInfrastructure.Interfaces`) поверх пула `Microsoft.Extensions.ObjectPool`: экземпляр берётся из пула при создании и возвращается при `Dispose`. Для Telegram используйте `ITelegramHtmlPreparer` из `JoinRpg.Common.Telegram` |
| **S3-хранилище файлов** | `AddJoinS3Storage()` (вызывается из `AddJoinWebPlatform`) | Синглтон `IAmazonS3` (AWS SDK, совместим с Яндекс Object Storage), `IFileS3Uploader` — загрузка потока в бакет с ретраями (до 3 повторов при `AmazonS3Exception`), `IFileDownloader` — скачивание по URL в поток (именованный `HttpClient` с таймаутом 10 с, лимит размера — параметр вызова). Health check «S3 storage»: при заполненных настройках проверяет бакет (`GetBucketLocation`) и исход последней реальной загрузки (права на запись); без настроек отвечает Healthy («Not configured»). Контракты и `S3StorageOptions` — в пакете `JoinRpg.Common.WebInfrastructure.Interfaces`, настройки — секция `S3BlobStorage` |

---

### Leader election

Для фоновой логики, которая должна работать ровно на одной реплике из N (например, Telegram long polling —
Bot API допускает одного активного poller'а на бота, а webhook из-за сетевой блокировки невозможен).
Перегрузка над `WebApplicationBuilder` конфигурацию берёт из builder'а; есть и вариант над
`IServiceCollection` (там конфигурацию передают явно):

```csharp
using JoinRpg.Common.WebInfrastructure.LeaderElection;

builder.AddLeaderElectedHostedService<MyPoller>();

internal class MyPoller : ILeaderElectedService
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        // Работаем, пока реплика — лидер. Токен отменяется при потере лидерства
        // и при остановке хоста: завершайтесь по отмене (Task.Delay(..., cancellationToken)).
    }
}
```

Реплика-лидер держит PostgreSQL advisory lock (`pg_try_advisory_lock`). Пока лок занят другой репликой,
эта периодически пытается его перехватить; при смерти лидера (process kill, обрыв соединения) сервер
освобождает лок сам, и следующая реплика подхватывает без ручного вмешательства.

- **База — существующая БД Data Protection** (`ConnectionStrings:DataProtection`, имя переопределяется
  параметром `connectionStringName`). Отдельная база и миграции не нужны: advisory locks не требуют таблиц.
- **Лок живёт на выделенном непулинговом соединении** (`Pooling=false` выставляет `PostgresLeaderLock`
  сам): advisory lock привязан к сессии, а пулинговое соединение EF Core вернулось бы в пул раньше unlock'а.
- Ключ лока — строка: advisory lock принимает только `bigint`, строка кодируется стабильным
  SHA-256-хешем (первые 8 байт). Параметр можно не передавать — по умолчанию ключом будет имя
  типа сервиса (`typeof(TService).FullName`): уникально per сервис. Явный `lockKey` нужен, только
  если несколько независимых сервисов должны делить один лок. Не берите appName: несколько
  лидер-выбираемых сервисов одного приложения поделили бы один лок и мешали бы друг другу.
  Учтите: в `pg_locks` ключ виден как число, а не как исходная строка.
- `retryDelay` — пауза между попытками перехвата, по умолчанию 5 секунд.
- Лидерство — best-effort: при сетевом разрыве без смерти процесса две реплики могут на короткое время
  считать себя лидерами (probe-проверка соединения каждые 5 секунд сокращает окно). Для строгой
  взаимной блокировки одновременных исполнений на уровне БД это не замена — только гарантия «один
  активный экземпляр» в норме. Это не заменяет Data Protection для интерактивных сценариев.

---

## Требования по конфигурации

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DataProtection": "Host=localhost;Port=5432;Database=joinrpg;Username=joinrpg;Password=..."
  },
  "Logging": {
    "Structured": false,
    "SelfLogEnabled": false,
    "LogLevel": {
      "Default": "Information",
      "Microsoft": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "JoinRpgHostNames": {
    "MainHost": "joinrpg.ru",
    "IdHost": "id.joinrpg.ru",
    "KogdaIgraHost": "kogda-igra.ru",
    "RatingHost": "rating.bastilia.ru"
  }
}
```

### Описание параметров

#### ConnectionStrings

| Ключ | Обязателен | Описание |
|------|------------|----------|
| `DataProtection` | Да, кроме `AddJoinWebPlatform<TKeysContext>` | Строка подключения PostgreSQL для хранения ключей Data Protection |
| Любой другой | По необходимости | Строки подключения для каждого DbContext, зарегистрированного через `AddJoinEfCoreDbContext` |

#### Logging

| Параметр | Тип | По умолчанию | Описание |
|----------|-----|--------------|----------|
| `Structured` | bool | `false` | `true` — JSON-формат логов (для production/Elasticsearch), `false` — текстовый формат (для разработки) |
| `SelfLogEnabled` | bool | `false` | Включить вывод внутренних ошибок Serilog в stderr |
| `LogLevel` | Dictionary | `{}` | Уровни логирования по категориям (аналог стандартного `Logging:LogLevel`) |

#### JoinRpgHostNames

| Параметр | Описание |
|----------|----------|
| `MainHost` | Основной сайт JoinRpg (например, `joinrpg.ru`) |
| `IdHost` | Портал аккаунтов (например, `id.joinrpg.ru`) |
| `KogdaIgraHost` | Сервис KogdaIgra |
| `RatingHost` | Сервис рейтинга Бастилии |

#### S3BlobStorage

Настройки S3-хранилища файлов (`S3StorageOptions`). Без них хост работает, но `IFileS3Uploader`
не сможет загружать (health check «S3 storage» отвечает Healthy «Not configured»).

| Параметр | По умолчанию | Описание |
|----------|--------------|----------|
| `Endpoint` | `null` | Адрес S3-совместимого API (например, `https://storage.yandexcloud.net`) |
| `AccessKey` / `SecretKey` | `null` | Ключи сервисного аккаунта |
| `BucketName` | `null` | Бакет для загрузок |
| `PublicBaseUrl` | `null` | Публичный адрес объектов бакета (например, CDN); если не задан — `{Endpoint}/{BucketName}` |
| `Enabled` | `true` | `false` полностью отключает хранилище, даже при заполненных ключах |

Хранилище считается настроенным (`Configured`), когда заполнены `Endpoint`, `AccessKey`, `SecretKey`, `BucketName` и `Enabled = true`.

#### RobotsTxt

Без настроек индексирование разрешено на всех хостах, кроме служебных `/health` и `/metrics`. Остальные запреты только явные.

| Параметр | По умолчанию | Описание |
|----------|--------------|----------|
| `MainHost` | `null` | Главный хост приложения. Если указан без порта, порт запроса не учитывается; пустая строка — то же, что `null`. Если задан — индексирование разрешено только на нём, остальные хосты (служебные домены и т.п.) получают `Disallow: /` |
| `DisallowAll` | `false` | Запретить индексирование целиком (например, для dev-окружения) |
| `DisallowedPaths` | `[]` | Пути приложения, закрытые от индексирования и на разрешённом хосте. Свои `/health` и `/metrics` инфраструктура закрывает сама |

Для рендерящего бота Baidu (`Baiduspider-render`, отдельный user-agent от обычного `Baiduspider`) в начало файла добавляется своя группа с `Crawl-delay: 10` — он прогоняет страницы через браузер и нагружает сайт сильнее обычного краулера. Запреты из общей группы в неё дублируются, как и общий запрет `Disallow: /` на закрытых хостах (`Baiduspider-render` не соответствует `*`, RFC 9309). Группа добавляется только там, где индексирование разрешено; значение `Crawl-delay` не настраивается.

Главный хост обычно берут из `JoinRpgHostNamesOptions` — какой из хостов «свой», знает только приложение:

```csharp
services.AddOptions<RobotsTxtOptions>()
    .Configure<IOptions<JoinRpgHostNamesOptions>>((robots, hostNames) =>
    {
        robots.MainHost ??= hostNames.Value.MainHost;
        robots.DisallowedPaths.AddRange(["/x-api"]);
    });
```
