# NuGet-пакеты

Часть `src/Common` публикуется на nuget.org и подключается в других репозиториях.

## Пакеты

| Пакет | Что внутри | Зависит от наших пакетов |
|---|---|---|
| `JoinRpg.Common.PrimitiveTypes` | типы-значения: типизированные Id, `Email`, `UserInfoHeader` и т. п. | генератора: он восстанавливается у потребителя, но не запускается (`exclude="Build,Analyzers"` в nuspec) |
| `JoinRpg.Common.PrimitiveTypes.SourceGenerator` | генератор `[TypedEntityId]` и `[TypedStringValue]` | — |
| `JoinRpg.Common.EntityFrameworkCore` | EF Core-конвертеры для типизированных Id, регистрация DbContext (`AddJoinEfCoreDbContext`: PostgreSQL, health check) | PrimitiveTypes |
| `JoinRpg.Common.WebInfrastructure` | Serilog, OpenTelemetry, health checks (включая Telegram), Data Protection, планировщик ежедневных джоб, логин через id.joinrpg.ru, HTML-санитайзеры (`AddJoinHtmlSanitizers`, пул через ObjectPool) | PrimitiveTypes, WebInfrastructure.Interfaces, EntityFrameworkCore, Telegram.Interfaces |
| `JoinRpg.Common.WebInfrastructure.Interfaces` | контракты фоновых джоб (`IJob`, `AddJob<T>()`, `IJobRepository`, `JobsOptions`) и HTML-санитайзеров (`IJoinSimpleHtmlSanitizer`, `IJoinRemoveAllHtmlSanitizer`, deprecated `IJoinTelegramHtmlSanitizer`) | — |
| `JoinRpg.Common.Telegram.Interfaces` | нейтральные контракты отправки, фабрики по `botKey`, bot info, чатов и HTML-preparer; результаты и ошибки без типов Telegram.Bot; transport options и имя meter | PrimitiveTypes |
| `JoinRpg.Common.Telegram` | реализация Telegram Bot API, DI, HTTP/SOCKS proxy, явная подготовка HTML, логи и метрики | Telegram.Interfaces; Telegram.Bot доступен только в runtime, его compile assets не передаются потребителю |
| `JoinRpg.Common.Postbox.Interfaces` | контракты отправки писем через Yandex Cloud Postbox без AWS SDK: `IPostboxSender`, `PostboxMessage`, `PostboxOptions` | PrimitiveTypes |
| `JoinRpg.Common.Postbox` | реализация отправки через Postbox, DI, проверка настроек на старте | Postbox.Interfaces; AWSSDK.SimpleEmailV2 доступен только в runtime, его compile assets не передаются потребителю |
| `JoinRpg.Common.WebComponents` | Blazor-компоненты, каталог — components.joinrpg.ru | PrimitiveTypes |
| `JoinRpg.Common.KogdaIgraClient` | HTTP-клиент к kogda-igra.ru | — |

Снаружи пакеты подключают [bastilia-rating](https://github.com/leotsarev/bastilia-rating) и
[TwilightRandom](https://github.com/leotsarev/TwilightRandom). Внутри решения те же проекты
подключаются ссылкой на проект, кроме генератора — его берут из NuGet (см.
[правку генератора](source-generator.md)).

## Как проект становится пакетом

Пакетом проект делает `<IsPackable>true</IsPackable>` в `.csproj` (по умолчанию `false`, см.
`Directory.Build.props`). Остальное добавляют `Directory.Build.targets` и `Directory.Build.BeforeCommon.targets`:

- адрес репозитория, лицензия MIT;
- символы и исходники вшиваются в сборку (`DebugType=embedded`, задаёт `Directory.Build.BeforeCommon.targets`, в `.csproj` не переопределяется).
  У остальных проектов `.pdb` отдельный, чтобы исходники не загружались в браузер вместе с WebAssembly
  (символы самих пакетов, на которые ссылается `JoinRpg.Blazor.Client`, туда попадают);
- `README.md` и `CHANGELOG.md` из каталога проекта кладутся в пакет, без README
  `dotnet pack` падает. README показывается на nuget.org, а после восстановления лежит в
  `~/.nuget/packages/<id в нижнем регистре>/<версия>/`. Перед публикацией в CHANGELOG собирается
  раздел этой версии из [фрагментов](#фрагменты-изменений) — только в рабочей копии workflow;
- PublicApiAnalyzers: публичный API перечислен в `PublicAPI.*.txt`, см.
  [Публичный API](#публичный-api);
- package validation: CI сравнивает пакет с последней версией на nuget.org, см.
  [Ломающее изменение](#ломающее-изменение);
- CS1591 («нет XML-комментария у публичного члена», кроме генератора) — предупреждение:
  недостающие комментарии дописывают постепенно, начиная с того, что трогаешь.

В `.csproj` пакета остаются `IsPackable`, `Description` (по-английски — для поиска на nuget.org)
и то, что отличает именно его. Значения из `Directory.Build.targets` пакет может переопределить.

Новый пакет нужно ещё добавить в матрицу `.github/workflows/nuget-publish.yml` и запустить
`scripts/Update-PublicApi.ps1`.

## Версия и публикация

Все пакеты выходят одной версией. На `master` это последний тег `vГГГГ.N` плюс число коммитов
после него (`2026.9.438`). `Version` в `.csproj` не задавать: workflow её перекрывает.

Публикация ручная: запустить `.github/workflows/nuget-publish.yml` с `master` (с другой ветки
выйдет prerelease-версия с именем ветки). Он публикует все пакеты матрицы, номер версии — в логе
job'а (`...<версия>.nupkg`). На nuget.org пакет появляется через несколько минут.

CI пакует все пакеты на каждом PR (шаг «Pack NuGet packages»), сломанная упаковка видна до
публикации.

### После публикации

Когда все пакеты опубликованы и появились в индексе nuget.org (CI берёт оттуда базу для сверки
API, без новой версии базой окажется предыдущая), тот же workflow открывает PR из ветки
`nuget-release/<версия>`. Если за 90 минут версия в индексе не появилась, job падает — перезапустить
его.
В нём, по состоянию коммита, с которого публиковали:

- записи «Не выпущено» и [фрагментов](#фрагменты-изменений) `changes/*/CHANGELOG.md` переезжают
  в раздел `## <версия> — <дата>` (`scripts/Stamp-Changelog.ps1`);
- строки `PublicAPI.Unshipped.txt` — корневого и фрагментов — переезжают в `PublicAPI.Shipped.txt`,
  а `CompatibilitySuppressions.xml` удаляются (`scripts/Ship-PublicApi.ps1`);
- опустевшие фрагменты удаляются.

Влитое в master позже остаётся в «Не выпущено», во фрагментах и в `Unshipped`.

PR открывается встроенным токеном GitHub Actions, поэтому CI на нём сам не запускается. Перед
мерджем закрыть и снова открыть PR — проверки стартуют. Записи CHANGELOG, исправленные или удалённые
в master после публикации, и `CompatibilitySuppressions.xml`, изменённый после публикации, скрипты
показывают предупреждениями прогона — их правят в этом PR руками. Символ, убранный из API после
публикации, скрипт сам помечает `*REMOVED*`.

Пока PR не влит, записи остаются в «Не выпущено» и фрагментах, строки API — в `Unshipped`. Если до этого выйдет следующая версия, её PR
заберёт их себе, а этот — закрыть.

## Документация пакета

- `README.md` — для того, кто подключает пакет: зачем он, установка, пример, основные типы,
  конфигурация, ограничения. Как устроен пакет внутри и как его править — не сюда, а в `docs/`.
- `CHANGELOG.md` — что изменилось для потребителя, по мотивам
  [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Фрагменты изменений

Всё, что PR пишет про пакет для следующего выпуска, лежит не в общих файлах, а в каталоге своей
задачи рядом с `.csproj`:

```
<пакет>/changes/<задача>/CHANGELOG.md                  # записи CHANGELOG
<пакет>/changes/<задача>/PublicAPI.Unshipped.txt       # новые и удалённые строки API
<пакет>/changes/<задача>/CompatibilitySuppressions.xml # подавления CP* для ломающего изменения
```

`<задача>` — номер issue (`6470`); если по одной issue несколько PR в один пакет — с уточнением
(`6470-rename`). Каждый PR создаёт свои файлы, поэтому параллельные PR не конфликтуют. Иначе
каждый из них дописывает строку в один и тот же подраздел «Не выпущено» и рядом стоящую строку
`Unshipped`, и после каждого мерджа остальные приходится ребейзить руками.

Как это работает:

- PublicApiAnalyzers складывает все файлы с именем `PublicAPI.Unshipped.txt` из `AdditionalFiles`, а
  package validation — все файлы подавлений (`ApiCompatSuppressionFile`); `Directory.Build.targets`
  подключает фрагменты в оба списка.
- `Update-PublicApi.ps1 -Change <задача>` и `Update-CompatibilitySuppressions.ps1 -Change <задача>`
  пишут во фрагмент задачи (см. [Публичный API](#публичный-api) и
  [Ломающее изменение](#ломающее-изменение)).
- После публикации [PR со штампом](#после-публикации) переносит опубликованное из фрагментов в
  `CHANGELOG.md` и `PublicAPI.Shipped.txt` и удаляет фрагменты.

Под `changes/` — только эти три имени ровно на глубине `changes/<задача>/`: штамп (и проверка
формата в CI) падает на любом другом файле там, иначе запись молча не попала бы в выпуск. Фрагмент
CHANGELOG без записей — тоже ошибка. Фрагмент API пишет скрипт: первой строкой в нём нужен
`#nullable enable`, без неё анализатор даёт RS0037. В разделе версии записи фрагментов идут в
порядке имён каталогов, посимвольно (`10000` раньше `6470`).

Git конфликт не покажет, а сборка в merge queue — да: два PR добавили во фрагменты одну и ту же
строку API (RS0025, дубль) или оба удалили одну. Тогда второму — ребейз и убрать строку из своего
фрагмента.

Корневые «Не выпущено» и `PublicAPI.Unshipped.txt` по-прежнему работают, так что старые PR
переделывать не нужно. Новые записи туда не писать.

## CHANGELOG

Запись добавляется в том же PR, что и изменение, во [фрагмент](#фрагменты-изменений)
`changes/<задача>/CHANGELOG.md` каждого затронутого пакета:

```markdown
### Исправлено
- `JoinDialog`: «Нет» и Esc больше не подтверждают действие. ([#6462](https://github.com/joinrpg/joinrpg-net/issues/6462))
```

Во фрагменте только подразделы `###` и записи, без заголовка файла и разделов `##`. Раздел
выпущенной версии — `## <версия> — <дата>`, его собирает PR после публикации (у 2026.9.438 и раньше
даты нет). Подразделы — «Ломающие изменения», «Добавлено», «Изменено», «Удалено», «Исправлено»,
пустые не пишутся; в разделе версии они идут в этом порядке.

- Пишется то, что видит потребитель: публичные типы и члены, параметры компонентов, поведение,
  формат, статика в `wwwroot`, минимальные версии зависимостей — в том числе бампы Dependabot:
  запись за них добавляет тот, кто вливает бамп. Рефакторинг, тесты и правки внутри
  `internal` — нет.
- Запись — одна строка `- ...`: тип или компонент и что изменилось, номер PR в конце. Подробности —
  в README или PR. Длинную запись можно переносить на следующие строки с отступом (продолжение
  при штампе переезжает вместе с записью) — но одна короткая строка предпочтительнее.
- Ломающее изменение — после которого код потребителя не соберётся или перестанет работать
  сценарий, который работал. У каждого — «Переход: ...».
- Правка генератора доходит до API `JoinRpg.Common.PrimitiveTypes` только после бампа генератора
  в `Directory.Packages.props`: запись в PrimitiveTypes — в PR с бампом.

Если PR меняет `PublicAPI.*.txt` пакета (в том числе во фрагменте), а ни его `CHANGELOG.md`, ни
фрагмент `changes/*/CHANGELOG.md` — нет, CI (job «NuGet changelog») падает. Тот же job разбирает
«Не выпущено» и все фрагменты штампом, как после публикации: ошибка формата видна в PR.

## Публичный API

Публичный API каждого пакета, кроме генератора, перечислен в `PublicAPI.Shipped.txt` и
`PublicAPI.Unshipped.txt` рядом с `.csproj` (формат —
[PublicApiAnalyzers](https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/PublicApiAnalyzers/PublicApiAnalyzers.Help.md)).
Публичный символ без строки в этих файлах — ошибка RS0016, строка без символа — RS0017, поэтому
изменение API видно в диффе PR.

Файлы правит скрипт: код-фикс анализатора пропускает сгенерированный код (Razor-компоненты,
`[TypedEntityId]`).

```powershell
pwsh scripts/Update-PublicApi.ps1 -Change 6470          # все пакеты, во фрагмент changes/6470/
pwsh scripts/Update-PublicApi.ps1 -Change 6470 -Project src/Common/PrimitiveTypes/JoinRpg.Common.PrimitiveTypes/JoinRpg.Common.PrimitiveTypes.csproj
```

Новое попадает во фрагмент `changes/<задача>/PublicAPI.Unshipped.txt`, удалённое из `Shipped` —
туда же строкой `*REMOVED*...` (без `-Change` — в корневой `Unshipped`, тогда параллельные PR
конфликтуют, см. [Фрагменты изменений](#фрагменты-изменений)). Строку, которой больше нет в коде,
скрипт убирает из любого `Unshipped` пакета — и корневого, и чужого фрагмента.
В `Shipped` — опубликованное на nuget.org; после публикации строки из `Unshipped` туда переносит
[автоматический PR](#после-публикации). После скрипта проверять `dotnet build --no-incremental`: инкрементальная
сборка может не показать RS0016.

Дубль строки в PublicAPI-файлах (RS0025) опаснее, чем выглядит: анализатор сообщает о дубле
и **молча перестаёт выдавать RS0016/RS0017 для всего проекта** — учёт API выключается (#6309).
Дублем считается и пара «символ с `~` и без» — например, `override ...OnParametersSet() -> void`
и `~override ...OnParametersSet() -> void`. Поэтому RS0025 — ошибка сборки. Update-PublicApi.ps1
его не показывает (он работает в режиме предупреждений): дубль всплывёт на обычной сборке.

## Ломающее изменение

CI падает с ошибкой CP*, если код, собранный против опубликованной версии, перестанет
компилироваться или запускаться с новой (CP0002 — удалён публичный метод или свойство). Если так и
задумано — запиши изменение в «Ломающие изменения» CHANGELOG и запиши подавления во
[фрагмент](#фрагменты-изменений) `changes/<задача>/CompatibilitySuppressions.xml`:

```powershell
pwsh scripts/Update-CompatibilitySuppressions.ps1 -Project <путь к .csproj> -Change 6470
```

Скрипт упаковывает пакет со сверкой с последней версией на nuget.org (другую — `-BaselineVersion`)
и генерацией подавлений. SDK пишет в выходной файл все нужные подавления, в том числе уже лежащие
в корневом файле и чужих фрагментах; скрипт оставляет только остальные. Повторный запуск после
правки кода пересчитывает файл задачи, а если подавления больше не нужны — удаляет его.

После публикации подавления устаревают: базой становится новая версия. Сборку они не ломают. Если
после публикации файл не меняли, его удалит [PR после публикации](#после-публикации). Генератор так не проверяется — у его пакета нет `lib/`, сравнивать нечего.
