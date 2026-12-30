# ADR010. Реклама горячих вакансий

## Статус

Частично реализовано. Первая итерация (MVP) подняла сквозной путь только для `SingleHotRole`;
лог рекламы (`AdvertisementLog`) с тех пор переведён на реальное хранение в БД (#4653), а затем
и каналы с расписаниями (`AdvertisementChannels`/`AdvertisementSchedules`, §2) — захардкоженных
заглушек больше нет, см. «Статус реализации» ниже. Безопасность секрета бота (§5) и CRUD-UI (§8)
по-прежнему отложены — есть только read-only дашборд `/admin/advertisement`; новые поля DataModel
по-прежнему требуют согласования с @leotsarev (см. [CLAUDE.md](../CLAUDE.md)), когда до них
дойдёт очередь.

## Статус реализации

MVP (`JoinRpg.Services.Advertisement` + `JoinRpg.Services.Advertisement.Test`) реализует
вертикальный срез — два способа (`SingleHotRole`, `NewlyOpenedProjectsDigest`), один вид канала
(Telegram); каналы, расписания и лог рекламы хранятся в БД:

- ✅ **§1 Доменные типы** — реализовано, с упрощениями: в БД `Kind` хранится как int
  (`AdvertisementChannelKind`), десериализация настроек по виду — в `AdvertisementEntityMapper`;
  нет обёртки `WeeklyAdvertisementSchedule` — дни недели хранятся прямо в
  `AdvertisementScheduleInfo.Days`.
- ✅ **§2 Хранение в БД** — реализовано. Таблицы `AdvertisementChannels`/`AdvertisementSchedules`
  созданы миграцией `202611242002126_AddAdvertisementChannelsAndSchedules`; бэкфилл переносит
  ранее захардкоженные каналы и расписания с сохранением Id (на расписания 1–4 ссылается
  `AdvertisementLogEntries.ScheduleId`; FK добавлен миграцией `AddAdvertisementLogScheduleForeignKey`).
  Колонка `LastRunDate` из исходного дизайна не создавалась —
  идемпотентность обеспечивает трекинг джоб ADR002 (`DailyJob`). Добавлена колонка
  `RegionsFilter` (nvarchar(max), null) — «Фильтр по регионам», задел под фильтрацию по региону
  игры, пока нигде не используется. Адресат Telegram-канала — канал, группа или супергруппа;
  в супергруппе с форумом можно указать тему (`TelegramChannelSettings.MessageThreadId`,
  `message_thread_id` в Bot API; без темы поле в `SettingsJson` не пишется); отправители
  получают `TelegramSendTarget` (чат + тема). Канал в админке заводят по ссылке на канал, чат,
  сообщение или тему (`t.me/имя`, `t.me/c/…`), обычную группу — по chat id: сервер разбирает
  ссылку, узнаёт чат через `getChat` и берёт тему, если чат — форум. Ссылку `t.me/c/чат/N` в форуме
  считаем ссылкой на тему N, хотя так же выглядит ссылка на сообщение N в общей теме — Bot API их
  не различает. Проверка доступа бота смотрит на чат целиком: проверить тему без отправки Bot API не
  позволяет, закрытая или удалённая тема обнаружится только при публикации. Таблица
  `AdvertisementLog` есть (миграция
  `202608261348069_AddAdvertisementLog`), `AdvertisementLogRepository` — реальная EF6-реализация
  поверх неё (не заглушка); anti-repeat роли (§4) и кулдаун проекта (§4) работают на реальных
  данных.
- ⚠️ **§3 Слои и проекты** — частично. Проект `JoinRpg.Services.Advertisement` создан и
  зарегистрирован через `AddJoinAdvertisement(this IJoinServiceCollection)` (не Autofac), но без
  выделенных `IAdvertisementChannelService`/`IAdvertisementDispatchService` — вся оркестрация в
  `SingleHotRoleAdvertisementJob` (ныне `AdvertisementJob`). Доставка — через `ISingleHotRoleSender`/`IAdvSenderFactory`
  (аналог `IAdvertisementSender` из ADR, но заточен под один способ) вместо
  `TelegramAdvertisementSender`. Репозитории каналов и расписаний переехали из hardcoded-заглушек
  в `JoinRpg.Dal.Impl` (`AdvertisementChannelRepository`, `AdvertisementScheduleRepository`,
  интерфейсы в `JoinRpg.Data.Interfaces`, регистрация в `Registraton.cs`);
  `HardcodedAdvertisement*Repository` удалены.
- ⚠️ **§4 Выборка контента** — реализованы шаги 1, 2 (кулдаун проекта), 3, 4, 5 (частично) для
  `SingleHotRole`: кандидаты — `IProjectRepository.GetPublicProjectsOpenForHotRoleAdvertisement()`,
  ранжирование игр — `AdvertisementGameRanking` (та же формула
  `ActiveClaimsCount / (AdvertisementCount + 1)`), кулдаун повторной рекламы проекта в канале —
  `IAdvertisementLogRepository.WasProjectAdvertisedAmongLastN` (проект пропускается, если он входит
  в последние `MinOtherAdvertisementsBetweenRepeats = 3` отправленные рекламы этого расписания —
  эквивалент «меньше 3 реклам других игр с прошлого раза»), выбор наименее рекламированной роли —
  `HotRoleSelector` (среди наименее рекламированных берётся персонаж с наибольшим `CharacterId`,
  т.е. созданный последним; выбор детерминированный, без `Random`). Для `NewlyOpenedProjectsDigest`
  реализованы своя выборка кандидатов (`IProjectRepository.GetPublicProjectsOpenedForClaimsInLastWeek()`)
  и та же валидация проекта (публичность/открытость заявок, кулдаун, карточка КогдаИгры в будущем
  со статусом Ок),
  лимит — хардкод-константа `MaxProjectsInDigest = 10`, запись в лог пачкой через
  `RecordAdvertisementBatch`. `HotRolesDigest`/`OpenVacanciesDigest` из исходного дизайна не
  реализованы. Anti-repeat роли (шаг «не повторять роль в канале») —
  реализован и работает: `AlreadySentForSchedule` считается по реальному логу.
- ❌ **§5 Секрет бота и безопасность** — не реализовано. Каналы используют общего бота из
  конфигурации приложения (`TelegramBotOptions`, тот же, что и для личных уведомлений);
  отправители получают `ITelegramSender` через `ITelegramServiceFactory`, а `TelegramBotClient`
  инкапсулирован в `JoinRpg.Common.Telegram`. `TelegramLoginOptions.BotName` остаётся только для
  подсказки «добавьте бота @…» в отказах при создании канала. `chatId` теперь лежит в
  `SettingsJson` канала в БД, но секрета бота в настройках нет — отдельного хранения/шифрования секрета по-прежнему нет. Джоба зарегистрирована как
  обычная ежедневная (`AddJob<AdvertisementJob>` из `JoinRpg.Common.WebInfrastructure.Interfaces`,
  `[JobDelay(9)]` = 09:00 UTC / 12:00 МСК), выполняется под роботом-админом — этот пункт §5
  реализован.
- ✅ **§6 Формирование сообщений** — реализовано для обоих способов: `SingleHotRole`
  (`TelegramSingleHotRoleSender.BuildMessage`) и `NewlyOpenedProjectsDigest`
  (`TelegramNewlyOpenedProjectsDigestSender.BuildMessage`): русский текст, ссылки через
  `ICharacterUriLocator` (заявка на роль) и `IUriLocator<ProjectIdentification>` (проект в дайджесте),
  HTML переживает телеграм-санитайзер (`b`/`strong`/`em`/`a`; `h1`-`h6` и
  `small` сознательно не используются — телеграм-санитайзер вырезает их вместе с содержимым), даты
  игры и регион/МГ — из `KogdaIgraGameData` (через `IProjectMetadataRepository.GetProjectDetails`,
  без обращения к `IKogdaIgraSyncClient`).
- ✅ **§7 Обработка ошибок доставки** — реализовано: `AdvertisementLogEntryInfo.Status`
  (`Sent`/`Failed`) пишется в реальный лог, anti-repeat (§4) учитывает только `Sent`-записи —
  провал доставки не блокирует повторную попытку в следующий запуск. Исключение при обработке
  одного расписания пишется в лог приложения и не останавливает остальные расписания. Кроме сбоя
  записи в `AdvertisementLog` после отправки: он останавливает джобу, потому что без журнала нет
  защиты от повторов.
- ⚠️ **§8 UI** — частично. CRUD-формы нет; есть read-only дашборд `/admin/advertisement`
  (`AdvertisementDashboard`, `[AdminAuthorize]`) с гридами каналов и расписаний (включая колонку
  «Фильтр по регионам»).

## Контекст

На сайте есть «горячие роли» — персонажи с флагом `IsHot`, которые организатор хочет срочно
закрыть игроками. Сейчас они видны только на странице
[`AdminHotRolesList`](../src/JoinRpg.Portal/Pages/Admin/AdminHotRolesList.cshtml.cs)
(`IHotCharactersRepository.GetHotCharactersFromPublicProjects()`), но нигде автоматически не
рекламируются.

Хотим регулярно и без ручного труда публиковать эти вакансии во внешних каналах (телеграм-каналы,
блоги в соцсетях), при этом:

- не спамить одну и ту же роль повторно в один и тот же канал;
- балансировать показ — давать эфир наименее часто рекламируемым играм и ролям;
- иметь возможность добавлять новые типы каналов (ЖЖ, другие соцсети) и разные форматы сообщений.

## Основные понятия

1. **Канал рекламы** (`AdvertisementChannel`) — один конкретный пункт назначения (телеграм-канал
   `@joinrpg_hot`, блог в соцсети). Может быть **общим** или привязанным к **одной игре**. В этой
   итерации настройка каналов доступна только администратору, но модель рассчитана на то, что дальше
   мастера будут заводить свои каналы и хранить в БД собственные секреты (см. §5).
2. **Вид канала** (`AdvertisementChannelKind`) — способ *технической доставки* сообщения. Пока один
   вид — `Telegram`. У каждого вида свои специфичные настройки (для телеграма: ИД бота, секрет бота,
   ИД целевого чата/канала).
3. **Способ рекламы** (`AdvertisementMethod`) — способ *формирования* сообщения. Три способа:
   `SingleHotRole` (реклама одной горячей роли), `HotRolesDigest` (дайджест горячих ролей разных
   игр), `OpenVacanciesDigest` (дайджест игр с открытыми вакансиями).
4. **Расписание рекламы** (`AdvertisementSchedule`) — связывает канал и способ и задаёт, *в какие
   дни* слать. Пока единственный тип расписания — по дням недели (например: Пн и Ср). Время суток не
   хранится: оно одно общее для всей рекламы и зашито в конфиге джобы, а `DailyJob` уже умеет
   запускаться в нужный час (см. §5).
5. **Запись об отправке** (`AdvertisementLogEntry`) — факт того, что конкретная вакансия/игра была
   отрекламирована в конкретном канале в конкретный момент. На основе этих записей строится выборка
   (см. ниже).

Разделение (2) «как доставить» и (3) «что написать» — намеренное: один канал (телеграм) можно
использовать и для рекламы одной роли, и для дайджеста; один способ (дайджест) работает в любом виде
канала.

## Решение

### 1. Доменные типы (`JoinRpg.DomainTypes`)

Новая папка `JoinRpg.DomainTypes/Advertisement/`.

Типизированные идентификаторы через существующий генератор `TypedEntityId` (как
`ProjectIdentification`):

```csharp
[TypedEntityId(ShortName = "AdvChannel")]
public partial record AdvertisementChannelIdentification(int Value);

[TypedEntityId(ShortName = "AdvSchedule")]
public partial record AdvertisementScheduleIdentification(int Value);
```

Перечисления:

```csharp
public enum AdvertisementChannelKind { Telegram = 1 }           // расширяется: LiveJournal, Vk...

public enum AdvertisementMethod
{
    SingleHotRole = 1,       // одна горячая роль
    HotRolesDigest = 2,      // дайджест горячих ролей разных игр
    OpenVacanciesDigest = 3, // дайджест игр с открытыми вакансиями
}
```

Настройки вида канала — иммутабельный полиморфный тип, который сериализуется в JSON (см. §2).
Базовый абстрактный тип + наследник на каждый вид:

```csharp
public abstract record AdvertisementChannelSettings(AdvertisementChannelKind Kind);

public sealed record TelegramChannelSettings(BotId BotId, BotSecret Secret, TelegramChatId ChatId)
    : AdvertisementChannelSettings(AdvertisementChannelKind.Telegram);
// Секрет бота хранится в БД вместе с остальными настройками — см. §5.
```

Иммутабельные «инфо»-снимки для сервисного слоя и UI (по образцу `ProjectInfo`):
`AdvertisementChannelInfo` (Id, `ProjectIdentification? ProjectId`, имя, вид, настройки),
`AdvertisementScheduleInfo` (Id, канал, `AdvertisementMethod`, дни недели).

Расписание — «по дням недели» (время суток не хранится, см. §5):

```csharp
public sealed record WeeklyAdvertisementSchedule(IReadOnlySet<DayOfWeek> Days);
```

### 2. Хранение в БД (`JoinRpg.Dal.Impl`, EF6)

DAL проекта — **EF6**, не EF Core (см. память проекта). Три новые таблицы.

**`AdvertisementChannels`**

| Колонка | Тип | Комментарий |
|---|---|---|
| `AdvertisementChannelId` | int PK identity | |
| `Name` | nvarchar | человекочитаемое имя для админки |
| `ProjectId` | int? FK Projects | `null` = общий канал; иначе привязан к 1 игре |
| `Kind` | int | `AdvertisementChannelKind` (1 = Telegram); десериализация настроек по виду — в `AdvertisementEntityMapper` |
| `SettingsJson` | nvarchar(max) | сериализованный `AdvertisementChannelSettings` (включая секрет бота), десериализация по `Kind` |
| `IsActive` | bit | мягкое отключение канала |

Специфичные настройки вида храним **JSON-колонкой** (одна таблица на все виды): виды будут
добавляться, а нормализованная схема на каждый вид (TPH/отдельные таблицы) потребовала бы миграцию
на каждый новый вид. Ценой этого — отсутствие FK/типобезопасности на уровне БД; целостность
обеспечивает сервисный слой при десериализации. Секрет бота лежит здесь же (см. §5 про
чувствительность и никогда-не-логировать).

**`AdvertisementSchedules`**

| Колонка | Тип | Комментарий |
|---|---|---|
| `AdvertisementScheduleId` | int PK identity | |
| `AdvertisementChannelId` | int FK | канал назначения |
| `Method` | int (enum) | `AdvertisementMethod` |
| `DaysOfWeekMask` | int | битовая маска дней недели (бит = `(int)DayOfWeek`; время суток общее, в конфиге джобы) |
| `RegionsFilter` | nvarchar(max)? | «Фильтр по регионам» (текст) — задел под фильтрацию по региону игры, пока нигде не используется |
| `IsActive` | bit | |

Колонка `LastRunDate` из исходного дизайна не понадобилась и не создавалась: идемпотентность
(at-most-once в сутки) обеспечивает трекинг джоб ADR002 (`DailyJob`).

**`AdvertisementLog`** — по одной строке на **каждую** отрекламированную роль/игру (не на отправку
целиком). Это принципиально для выборки «не повторять роль» и «наименее часто рекламируемые
игры/роли» — их считаем обычными `GROUP BY … COUNT`/`WHERE NOT EXISTS`, без разбора JSON.

| Колонка | Тип | Комментарий |
|---|---|---|
| `AdvertisementLogEntryId` | int PK identity | |
| `AdvertisementChannelId` | int FK | где рекламировали |
| `Method` | int (enum) | каким способом (для аналитики) |
| `ProjectId` | int FK | какая игра |
| `CharacterId` | int? FK | какая вакансия (роль); `null` для `OpenVacanciesDigest` |
| `SentAt` | datetimeoffset | момент отправки |
| `Status` | int (enum) | `Sent` / `Failed` — вести и провалы для диагностики |

Миграцию добавляем по [ef-migrations.md](ef-migrations.md). Новые поля/сущности DataModel
согласовать с @leotsarev.

### 3. Слои и проекты

Отдельный конвейер, **не** переиспользуем систему уведомлений (ADR003): у уведомлений получатель —
`UserId` с его каналами и подписками, а тут получатель — публичный канал; шаблонизация и выбор
получателя другие. Переиспользуем только низкоуровневый `JoinRpg.Common.Telegram` (отправка HTML в
конкретный chat).

Один новый сервисный проект (по образцу `JoinRpg.Services.Notifications`):

- **`JoinRpg.Services.Advertisement`** — доменный сервис.
  - `IAdvertisementChannelService` — CRUD каналов и расписаний (админ-операции: создание,
    редактирование настроек, включение/выключение). Проверка `IsAdmin`.
  - `IAdvertisementDispatchService` — ядро: для сработавшего расписания выбирает контент
    (см. §4), формирует сообщение (см. §6), отправляет через нужный `IAdvertisementSender`,
    пишет `AdvertisementLog`.
  - `IAdvertisementSender` — абстракция доставки по виду канала; реализация
    `TelegramAdvertisementSender` поверх `JoinRpg.Common.Telegram`. Диспетчеризация по
    `AdvertisementChannelKind` (легко добавить ЖЖ/соцсети).

Хранилище — **расширяем существующие репозитории в `JoinRpg.Dal.Impl`** (интерфейсы в
`JoinRpg.Data.Interfaces` / `JoinRpg.Data.Write.Interfaces`), без отдельного `Dal`-проекта: чтение
каналов, расписаний, лога и выборочные запросы. Мутирующие репозитории — через `IUnitOfWork.GetXxx()`
(см. память проекта «write-репозитории через UnitOfWork»), иначе `SaveChanges` на другом `DbContext`
потеряет изменения.

Источник горячих ролей — существующий `IHotCharactersRepository`
(`GetHotCharactersFromPublicProjects()`), возможно с новыми перегрузками (фильтр по игре для
канала, привязанного к проекту).

**Регистрация в DI** — по возможности через стандартный `Microsoft.Extensions.DependencyInjection`
(метод-расширение `AddAdvertisement(this IServiceCollection)`), а не через Autofac-модуль. К Autofac
привязываемся только там, где иначе нельзя (интеграция с уже автофаковой частью графа).

### 4. Выборка контента

Триггер — ежедневная джоба (см. §5). За один запуск по **каждому** сработавшему сегодня
`AdvertisementSchedule` делаем **ровно одну** отправку. Для расписания:

1. **Кандидаты.** Для `SingleHotRole`/`HotRolesDigest` — горячие роли из публичных проектов; если
   канал привязан к игре — только из неё (для привязанного канала `HotRolesDigest` тоже допустим —
   это дайджест горячих ролей одной игры). Для `OpenVacanciesDigest` — «игры с открытыми
   вакансиями»: `IsAcceptingClaims` **и** `IsPublicProject` **и** есть хотя бы одна открытая роль.
2. **Anti-repeat — жёсткий**: роль, уже присутствующая в `AdvertisementLog` для этого канала со
   `Status = Sent`, **никогда** не рекламируется в нём повторно (`WHERE NOT EXISTS`). Аналогично для
   игр в `OpenVacanciesDigest`. Роль, которая перестала быть горячей и снова стала, **тоже** больше
   не показывается: правило трактуется как «показана однажды = больше никогда». Записи со
   `Status = Failed` при этом **не** блокируют — провал доставки равнозначен «роль ещё не
   рекламировалась» (см. §7), и в следующий запуск она снова кандидат.
3. **Ранжирование** среди оставшихся кандидатов — по убыванию веса игры:

   ```
   вес(игра) = ActiveClaimsCount(игра) / КОЛ-ВО_РАЗ_РЕКЛАМЫ_ВАКАНСИЙ(игра)
   ```

   Числитель — то же число активных заявок, по которому ранжируются игры на главной
   (`ProjectListManager` сортирует `OrderByDescending(p => p.ActiveClaimsCount)`), — переиспользуем
   его, а не сырой `COUNT` всех `Claim`. Знаменатель — число записей `AdvertisementLog` по этой игре
   (по всем каналам). Формула даёт преимущество более крупным играм (больше активных заявок) и
   одновременно поднимает наверх редко рекламированные. Игру, которую ещё ни разу не рекламировали
   (знаменатель = 0), считаем максимально приоритетной (вес = +∞).
4. **Выбор роли внутри игры** (для `SingleHotRole`/`HotRolesDigest`): среди горячих ролей игры берём
   те, что рекламировались наименьшее число раз (по `AdvertisementLog`, все каналы), и из них
   выбираем **случайную**. Так реклама не залипает на одной роли крупной игры.
5. По способу:
   - `SingleHotRole` — top-1 роль (из игры с наибольшим весом).
   - `HotRolesDigest` — до `MaxRolesInDigest` ролей.
   - `OpenVacanciesDigest` — до `MaxGamesInDigest` игр.

   Лимиты дайджеста — **хардкод-константы** в коде (`MaxRolesInDigest = 5`, `MaxGamesInDigest = 5`),
   не настройка канала/расписания. Если подходящих кандидатов меньше лимита (например, у привязанного
   к игре канала мало горячих ролей) — шлём **неполный** дайджест, запуск не пропускаем; пропускаем
   только когда кандидатов нет вовсе.
6. Пишем в `AdvertisementLog` по строке на каждую вошедшую роль/игру.

Так как anti-repeat жёсткий, множество кандидатов для канала со временем исчерпывается — это ожидаемо
(роль либо закрыли, либо она перестала быть горячей, либо её уже показали). При появлении новых
горячих ролей они попадают в выборку автоматически.

### 5. Секрет бота и безопасность

Секрет бота **хранится в БД** (в `SettingsJson` канала), потому что каналы (и в перспективе — сами
мастера) настраивают собственных ботов; общего бота из конфигурации приложения недостаточно. Это
чувствительные данные:

- никогда не логировать `SettingsJson`/секрет (в отличие от `NotificationServiceImpl`, который логирует
  сообщение целиком) — в лог идут только Id и вид канала;
- не отдавать секрет в UI/API после сохранения (write-only поле: показываем «задан/не задан»);
- **шифровать секрет прикладным Data Protection.** В проекте уже настроен ASP.NET Core Data
  Protection (`AddJoinDataProtection` в `JoinRpg.Common.WebInfrastructure`, ключи в БД через
  `DataProtectionDbContext`). Секрет оборачиваем через `IDataProtector` (purpose
  `"AdvertisementChannel.BotSecret"`): `Protect()` перед сохранением, `Unprotect()` в джобе; в БД
  лежит шифртекст. Чтобы проект рекламы не зависел от `WebInfrastructure`, прячем это за интерфейсом
  `ISecretProtector` в низком слое, реализация через `IDataProtector` регистрируется в composition
  root (Portal). Шифрование прикладное — не зависит от СУБД (проект поддерживает и PostgreSQL, и SQL
  Server). Дополнительную защиту самих DP-ключей (`ProtectKeysWith…` через сертификат/KeyVault) на
  этой итерации **откладываем**: DP-ключи и шифртекст лежат в одной БД — принимаем как осознанный
  компромисс MVP.

Джоба выполняется под роботом-админом (имперсонацию включает раннер через
`IJobImpersonator`/`RobotJobImpersonator`, см. ADR009) — админ-проверки в сервисах проходят сами собой.

**Тип джобы.** Одна **ежедневная** джоба (`IJob`, планировщик `MidnightJobsScheduler`, ADR002),
запускаемая **каждый день в 12:00 по МСК** (`[JobDelay(9)]` = 09:00 UTC). Она перебирает активные расписания,
чей `DaysOfWeekMask` включает сегодняшний день недели, и выполняет по одной отправке на каждое;
at-most-once в сутки обеспечивает трекинг самого `DailyJob` (ADR002) — колонка `LastRunDate` не
нужна и не создавалась. Отдельное время суток на расписание не нужно.

### 6. Формирование сообщений

Каждый `AdvertisementMethod` — свой билдер текста. Требования:

- строки, видимые пользователю, — на **русском** (CLAUDE.md); локализуемые строки — в
  `JoinRpg.Portal`/`JoinRpg.Services.Email`, в проекте рекламы — `TODO[Localize]`;
- ссылки на игру/роль строить через `IProjectUriLocator`/`ICharacterUriLocator`, не хардкодить
  (память «URL строить через IUriLocator»);
- для телеграма отдавать HTML, переживающий телеграм-санитайзер (как `TelegramSenderJobService`);
- данные о датах игр — через существующую интеграцию КогдаИгра (`IKogdaIgraSyncClient`), как в
  `AdminHotRolesList`.

Трассировка — через `ActivitySource`, как в `NotificationServiceImpl`.

### 7. Обработка ошибок доставки

Провал отправки эквивалентен «роль/игру никогда не рекламировали»: пишем запись со `Status = Failed`
(для диагностики), но anti-repeat её игнорирует — учитываются только `Status = Sent`. Значит в
следующий запуск роль снова кандидат, отдельного механизма ретраев не требуется. Для дайджеста
статус проставляется по факту отправки сообщения целиком (все вошедшие роли/игры получают одинаковый
статус этой отправки).

### 8. UI

Только администраторская часть (в этом ADR): CRUD каналов и расписаний. По образцу существующих
админ-страниц (`AdminHotRolesList`) — Razor Page под `[AdminAuthorize]` или Blazor-остров. При
островах помнить: Portal на **Bootstrap 3** (память проекта). Секрет бота — write-only поле
(см. §5). Модерации/предпросмотра перед отправкой в этой итерации нет — джоба формирует и сразу
отправляет.

## Последствия

- Гибкость по видам каналов (JSON) и способам (enum + билдеры) без переписывания ядра.
- Лог с гранулярностью «строка на роль/игру» — единственный источник и для anti-repeat, и для
  балансировки эфира; выборки остаются SQL `GROUP BY`/`NOT EXISTS`.
- Отдельный конвейер не смешивается с персональными уведомлениями и не тянет их модель получателя.
- Секрет бота в БД поддерживает будущий сценарий «мастер заводит свой канал», но требует аккуратности
  с логами/UI и, желательно, шифрования колонки.

## Валидация на уровне сервиса

- Комбинация «канал + способ» проверяется в `IAdvertisementChannelService`. `HotRolesDigest`
  допустим и для общего, и для привязанного к игре канала; ограничения на прочие сочетания —
  по мере надобности (например, осмысленность `OpenVacanciesDigest` для привязанного канала).
- Настройки вида канала обязаны соответствовать `Kind` при десериализации `SettingsJson`.

