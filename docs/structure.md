# Структура проектов и правила размещения кода

Этот документ описывает, куда добавлять новый код и как устроены проекты решения.

## Соглашения по `.csproj`

Общие настройки лежат в `Directory.Build.props` в корне репозитория и применяются ко всем проектам
автоматически. Не дублировать их в отдельных `.csproj`. В частности:

- **`InternalsVisibleTo` не добавлять вручную.** `Directory.Build.props` уже открывает `internal`-типы
  каждого проекта `XXX` его тестовым проектам `XXX.Test` и `XXX.Tests`. Достаточно назвать тестовый
  проект по этому шаблону.
- `Nullable`, `ImplicitUsings`, `TargetFramework`, `GenerateDocumentationFile`, `WarningsAsErrors` и
  прочие общие свойства тоже заданы централизованно — не переопределять без необходимости.

### Кросс-слойные интерфейсы (`JoinRpg.Interfaces`)

`ICurrentUserAccessor` — текущий пользователь, `INotificationService` — очередь уведомлений, `IAvatarLoader` — адрес аватарки по её id. Контракты фоновых задач — в `JoinRpg.Common.WebInfrastructure.Interfaces`.

## Правила локализации

- `JoinRpg.Portal` и `JoinRpg.Services.Email` — могут содержать видимые пользователю строки.
- Все остальные проекты **не должны** содержать видимых пользователю строк и должны быть нейтральны к локализации. Использовать `TODO[Localize]` при нарушении этого правила.

## Полный список проектов

Физически проекты лежат в папках по семействам: `src/Common/` (в том числе подпапки
`PrimitiveTypes/`, `WebInfrastructure/`, `WebComponents/`), `src/Web/` (все `JoinRpg.Web.*`,
`JoinRpg.WebPortal.*`, `JoinRpg.Portal.*`, `JoinRpg.Blazor.Client`, `JoinRpg.Mcp`,
`JoinRpg.XGameApi.Contract` — включая их тестовые проекты), `src/JoinRpg.IdPortal/`. Тестовые
проекты лежат на диске рядом со своими проектами. Ниже — логическое описание по слоям.

### Common
- `JoinRpg.Helpers` — утилиты без зависимостей от проекта
- `JoinRpg.Markdown` — обработка Markdown (Markdig)
- `JoinRpg.PrimitiveTypes` — доменные типы-значения: идентификаторы и Value Objects (в подпапке `src/Common/PrimitiveTypes/` вместе с тестами и source generator)
- `JoinRpg.Common.EntityFrameworkCore` — generic EF Core ValueConverter для `[TypedEntityId]`-типов, реализующих `IEntityId<TSelf,TValue>` (не составные id), и регистрация DbContext `AddJoinEfCoreDbContext<T>()` (PostgreSQL, EntityFramework.Exceptions, health check) — лёгкая зависимость для проектов, которым нужен EF Core-контекст без тяжёлого WebInfrastructure
- `JoinRpg.Common.WebInfrastructure` — веб-инфраструктура: логирование (Serilog), кеш, DataProtection, хосты ежедневных и бесконечных джоб (`AddMidnightJobs`, `AddContinuousJobs`, оба вызываются из `AddJoinWebPlatform`; контракты — в `JoinRpg.Common.WebInfrastructure.Interfaces`), общий OIDC-логин через id.joinrpg.ru для сателлитных сайтов (`AddJoinRpgAuthentication`, приложение-специфичная часть — через `IJoinUserLoginHandler`), HTML-санитайзеры (`AddJoinHtmlSanitizers`, пул через ObjectPool), Telegram health check и подключение Telegram-метрик. Ссылается только на Telegram-контракты, не на реализацию
- `JoinRpg.Common.WebInfrastructure.Interfaces` — контракты фоновых джоб (`IJob`, `IJobRepository`, `IJobRunner`, `JobsOptions`, `AddJob<T>()`, `IContinuousJob`, `AddContinuousJob<T>()`) и HTML-санитайзеров (`IJoinSimpleHtmlSanitizer`, `IJoinRemoveAllHtmlSanitizer`, deprecated `IJoinTelegramHtmlSanitizer`): лёгкая зависимость для проектов, объявляющих джобы или рендерящих markdown, без тяжёлого WebInfrastructure
- `JoinRpg.Common.Telegram.Interfaces` — публикуемые нейтральные контракты Telegram: фабрика по `botKey`, отправка и структурные ошибки, bot info, discovery/доступ чатов, `ITelegramHtmlPreparer`, transport options и `TelegramDiagnostics.MeterName`. Не зависит от Telegram.Bot
- `JoinRpg.Common.Telegram` — публикуемая реализация Telegram Bot API: `AddJoinRpgTelegram`, отправка без собственного retry, bot info, разовый discovery и проверка доступа, явная подготовка HTML, логи и метрики. Не зависит от WebInfrastructure и доменных проектов JoinRpg; Telegram.Bot не передаёт compile assets потребителям
- `JoinRpg.Common.Postbox.Interfaces` — публикуемые контракты отправки писем через Yandex Cloud Postbox: `IPostboxSender`, `PostboxMessage`, `PostboxOptions`. Не зависит от AWS SDK
- `JoinRpg.Common.Postbox` — публикуемая реализация: `AddJoinRpgPostbox`, отправка готового письма и разбор ошибок Postbox. Очередь, подпись и markdown — в `JoinRpg.Services.Notifications`
- `JoinRpg.Common.BastiliaRatingClient` — HTTP-клиент к сайту клуба #Бастилия
- `JoinRpg.Common.KogdaIgraClient` — HTTP-клиент к сервису KogdaIgra (сырые вызовы API)
- `JoinRpg.Common.WebComponents` — базовые Razor-компоненты. Правила для компонентов, в том числе bUnit-тест у каждого, — [STANDARDS.md](../src/Common/WebComponents/JoinRpg.Common.WebComponents/STANDARDS.md).

### DAL
- `JoinRpg.DataModel` — EF-сущности (схема БД). Без логики. Логику — в `JoinRpg.PrimitiveTypes` или в `JoinRpg.Domain` как методы-расширения. Можно реализовать `IValidatableObject` для проверки перед сохранением. Ограничения БД всегда предпочтительнее.
- `JoinRpg.Data.Interfaces` — интерфейсы репозиториев (чтение). Использовать максимально специфичные методы, чтобы избежать lazy load. Избегать отдачи объектов DataModel
- `JoinRpg.Data.Write.Interfaces` — `IUnitOfWork` для записи. Использовать только из сервисного слоя
- `JoinRpg.Dal.Impl` — реализация репозиториев (EF + MS SQL). Не ссылаться снаружи
- `JoinRpg.Dal.Notifications` — DbContext и репозиторий для хранения уведомлений
- `JoinRpg.Dal.JobService` — DbContext для отслеживания выполнения ежедневных задач (`JobRepository : IJobRepository`, журнал `DailyJobRuns`); подключают Portal и IdPortal
- `Joinrpg.Dal.Migrate` — инструмент миграций БД (точка входа)

### Core
- `JoinRpg.Interfaces` — кросс-слойные интерфейсы (пользователь, уведомления)
- `JoinRpg.Domain` — доменная логика (методы-расширения над DataModel). Устаревший проект. Вместо использования сущностей БД с методами расширения в доменной логике, надо использовать доменные объекты в `JoinRpg.PrimitiveTypes`
- `JoinRpg.Web.Identity` — реализация ASP.NET Core Identity (`MyUserStore`, `CurrentUserAccessor`, `ExternalLoginProfileExtractor`). На проект ссылаются оба портала, поэтому здесь же их общий код, которому не место в NuGet-пакетах: регистрация по email/паролю (`AccountRegistrationService`, капча), ссылки на страницы IdPortal (`IdPortalLinks`), `SiteBanners/` — показ и закрытие баннера сайта ([ADR034](adr034-site-banners.md))
- `JoinRpg.Web.UserProfile` — ViewModel профиля/соцсетей и билдер над доменным `UserInfo` (`ProviderDescViewModel`, `UserLoginInfoViewModel`, `UserLoginInfoViewModelBuilder`), без зависимости на `JoinRpg.DataModel`; используется и Portal, и IdPortal
- `JoinRpg.BlobStorage` — аватарная политика поверх общего файлового хранилища: лимит размера, whitelist image-типов, именование файлов, резолв публичного URI (`AvatarUriResolver`). Сама S3-инфраструктура (клиент `IAmazonS3`, загрузка `IFileS3Uploader` с ретраями, скачивание `IFileDownloader`, health check «S3 storage», регистрация `AddJoinS3Storage` внутри `AddJoinWebPlatform`) живёт в `JoinRpg.Common.WebInfrastructure`, контракты и `S3StorageOptions` — в `JoinRpg.Common.WebInfrastructure.Interfaces`. При создании `AmazonS3Config`/`AmazonSimpleEmailServiceV2Config` (см. `AmazonS3Registration` в Common.WebInfrastructure и Postbox в `JoinRpg.Services.Notifications`) обязательно `RequestChecksumCalculation`/`ResponseChecksumValidation = WHEN_REQUIRED` — Yandex Object Storage и Postbox не поддерживают проактивные CRC32/CRC64-чексуммы, включённые по умолчанию в AWSSDK.S3/AWSSDK.SimpleEmailV2 начиная с 3.7.412.0 (см. [aws-sdk-net#3610](https://github.com/aws/aws-sdk-net/issues/3610)). Не убирать эту настройку как "лишнюю" при будущих апгрейдах SDK

### Services
- `JoinRpg.Services.Interfaces` — контракты сервисов. 1 метод = 1 действие пользователя
- `JoinRpg.Services.Impl` — реализация бизнес-логики. Проверять права самостоятельно, не доверять входным данным. Инкапсулировать операции чтения (кроме выборки по первичному ключу) внутри репозиториев
- ~~`JoinRpg.Services.Email`~~ — удалён: все уведомления мигрировали в `JoinRpg.Services.Notifications`.
  Одноимённый namespace ещё жив внутри `JoinRpg.Services.Impl` (`MassProjectEmailService`)
- `JoinRpg.Services.Drp` — временный код восстановления после потери основной БД ([DRP-план](https://github.com/joinrpg/joinrpg-net/pull/5459)): разбор базы уведомлений в события по заявкам. Удаляется, когда восстановление закончено
- `JoinRpg.Services.Export` — экспорт в .xlsx (ClosedXML). Не знает ничего о специфике JoinRpg — универсальный компонент.
- `JoinRpg.Services.Notifications` — оркестровка многоканальных уведомлений
- `JoinRpg.Integrations.KogdaIgra` — бизнес-логика синхронизации с KogdaIgra
- `PscbApi` — HTTP-клиент к платёжной системе ПСКБ

### Portal (основной сайт; физически — `src/Web/JoinRpg.Portal`)
- `JoinRpg.Portal` — основное ASP.NET Core приложение. Только UI, хранить тут как можно меньше кода. В идеале метод контроллера просто вызывает соот. ViewService внутри JoinRpg.WebPortal.Managers и отдает результат в View или редиректит в случае успеха.
- `JoinRpg.CommonUI.Models` — общие перечисления для UI и email
- `JoinRpg.WebPortal.Models` — legacy MVC ViewModels. Ссылаться отсюда на `JoinRpg.Web.*` можно (legacy-модель
  может держать модель компонента), в обратную сторону — нельзя: `Web.*` не зависит от legacy-моделей. Поэтому
  если компоненту из `Web.*` нужна модель, которую собирает класс отсюда, — перенести модель в этот `Web.*`-проект
  (без доменных зависимостей), билдер — в `JoinRpg.WebPortal.Managers`. То, что остаётся здесь (навигация
  персонажа, вводные), сводится с ней в модель страницы — в самой legacy-модели или в `JoinRpg.Portal/Models`.
  Образец — форма регистрации (#5840): `CheckInClaimViewModel`, `CheckInClaimViewModelBuilder`,
  `CheckInClaimPageModel`; обсуждение заявки (ADR026): `ClaimViewModel.Discussion`.
- `JoinRpg.WebPortal.Managers` — подготовка ViewModels для веб-портала

### Web (разделяемые UI-компоненты; физически — вся веб-группа в `src/Web/`)
- `JoinRpg.Web.ProjectCommon` — общий UI для всех страниц, относящимся к проектам; здесь же живут общие селекторы (персонажи, группы, мастера, сетки ролей) с минимальными клиентскими интерфейсами (`ICharactersClient`, `IRolesListSelectorClient` и т.п.) — потребителю достаточно ссылаться на ProjectCommon, не тянут полные клиенты слоя мастерских инструментов; в `CurrentUser/` — текущий пользователь и права в проекте для островов ([island-current-user.md](island-current-user.md))
- `JoinRpg.Web.Games` — UI страниц описания проекта, настроек проекта, etc
- `JoinRpg.Web.Claims` — UI для заявок игроков
- `JoinRpg.Web.Comments` — UI обсуждения (комментарии заявки и темы форума): модель, статические компоненты дерева и формы ответа ([ADR026](adr026-comment-discussion.md)); построитель модели — в `JoinRpg.WebPortal.Managers`
- `JoinRpg.Web.Accommodation` — UI размещения игроков и приглашений к совместному проживанию
- `JoinRpg.Web.Plots` — UI для вводных (сюжетные элементы/квесты для игроков); зависит от `JoinRpg.Web.CharacterGroups` (вводная-сетка ролей рендерит `ProjectRoleGrid`, ADR029)
- `JoinRpg.Web.CharacterGroups` — UI для групп персонажей
- `JoinRpg.Web.CheckIn` — UI для регистрации игроков на игре
- `JoinRpg.Web.Schedule` — UI расписания мероприятий игры
- `JoinRpg.Web.ProjectMasterTools` — инструменты мастера игры, разнообразные инструменты, не видные игроку.
- `JoinRpg.Web.AdminTools` — инструменты администратора платформы
- `JoinRpg.Web.UriLocators` — единая реализация URI-локаторов (`UriLocator`, partial-файлы по областям) и `IBaseUriProvider` ([ADR032](adr032-single-uri-locator.md)). Ссылки пишутся строками и всегда абсолютные; `AddUriLocator()` вызывают и `Portal`, и `Blazor.Client`, а `IBaseUriProvider` регистрирует хост. Ссылается на `Web.*`, где объявлены интерфейсы локаторов, и ни на что серверное. Новую ссылку острова добавлять сюда вместе со случаем в `UriLocatorRouteTests` (`JoinRpg.Portal.Test/UriRouting`)
- `JoinRpg.XGameApi.Contract` — DTO-контракты API для интеграции с внешними игровыми системами
- `JoinRpg.Blazor.Client` — Blazor WebAssembly клиент (в процессе миграции страниц)
- `JoinRpg.Mcp` — MCP-сервер joinrpg.ru для интеграции с ИИ-инструментами

### IdPortal (портал аккаунтов)
- `JoinRpg.IdPortal` — отдельное ASP.NET Core приложение для управления аккаунтами. Регистрация по email/паролю и письма подтверждения email живут только здесь: Portal на `/Account/Register` редиректит в IdPortal, ссылки строит `IdPortalLinks` из `JoinRpg.Web.Identity`. Код из письма проверяет то приложение, которое его выпустило (имена приложений Data Protection разные), поэтому `/Account/ConfirmEmail` в Portal временно принимает коды из писем, отправленных до переезда
- `JoinRpg.IdPortal.Client` — острова Blazor WebAssembly для IdPortal, интерфейсы их клиентов и HTTP-реализации; серверные реализации и API — в `JoinRpg.IdPortal/WebApi` ([ADR001](adr001-blazor.md))
- `JoinRpg.IdPortal.OAuthServer` — сервер авторизации на OpenIddict: клиенты, согласия, `IdPortalDbContext`, ежедневная очистка токенов

### WebComponentBook (каталог компонентов)
- `JoinRpg.Common.WebComponentBook.Portal` — ASP.NET Core приложение, хостит клиент как статические файлы (аналог Storybook)
- `JoinRpg.Common.WebComponentBook.Client` — Blazor WebAssembly клиент с каталогом компонентов

### Tests
- `JoinRpg.TestHelpers` — общие тестовые утилиты
- `JoinRpg.TestHelpers.SqlServer` — SQL Server для тестов на Testcontainers: образ и база с параметрами прода. Отдельно, чтобы Testcontainers не тянулся во все тестовые проекты
- `JoinRpg.DataModel.Mocks` — моки DataModel
- Тестовые проекты для каждого слоя: Domain, Services.Impl, Portal, IdPortal, Managers, Models, PrimitiveTypes, PrimitiveTypes.SourceGenerator, Markdown, Helpers, Notifications, KogdaIgra, CommonUI.Models, EntityFrameworkCore
- `src/Common/Bunit/BunitWaitTimeout.cs` — таймаут ожидания bUnit, `Directory.Build.targets` сам подключает его проектам со ссылкой на `bunit`. В самих тестах таймаут у `WaitFor*` не задавать
- Тесты лежат на диске рядом со своими проектами; в solution тесты веб-группы (`Web.*`, `WebPortal.*`, `Portal.Test`) показаны рядом с кодом в папке `/Web/`, остальные — в папке `/Tests/`

Не используем Moq/NSubstitute. Предпочитаем классические юнит-тесты мокистким.
