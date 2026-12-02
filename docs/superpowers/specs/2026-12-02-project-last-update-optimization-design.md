# Оптимизация GetProjectWithLastUpdateQuery (issue #6352)

## Контекст и зачем

`ProjectRepository.GetProjectWithLastUpdateQuery` (`src/JoinRpg.Dal.Impl/Repositories/ProjectRepository.cs:206`)
строит union шести подзапросов `GROUP BY ProjectId → MAX(дата)` по целым таблицам
(`Comments` 611 тыс., `Characters` 124 тыс., `Claims` 103 тыс., `CharacterGroups` 35 тыс.,
`PlotElements` 33 тыс., `PlotFolders` 8 тыс. строк на проде) и джойнит результат к проектам.
Каждый вызов агрегирует ~915 тыс. строк. По `sys.dm_exec_query_stats` на проде: max grant 117 МБ,
max worker time 326 с. 2026-12-02 это был один из запросов, уронивших продовый SQL Server
(Error 701, insufficient memory).

Анализ использований показал, что точная дата последнего обновления нужна далеко не везде:

- **Главная страница и список игр** (`ProjectListManager.LoadHomeModel`/`LoadModel`) — самый
  горячий анонимный трафик — сортируют по `ActiveClaimsCount`; `LastUpdatedAt` не используют
  вообще (`ProjectListItemViewModel` его не принимает).
- `ProjectListViewService.GetProjects` (выпадающие списки) и `GlobalScheduleController`
  (x-game-api) дату не используют.
- Единственный потребитель даты из `GetProjectsBySpecification` — админский грид
  `AdminProjectGrid` (колонка «Обновлено»); сортирует он по `ProjectId desc`.
- Рекламные выборки (`GetPublicProjectsOpenForHotRoleAdvertisement`,
  `GetPublicProjectsOpenedForClaimsInLastWeek`) используют дату только как порог
  «обновлялся за последние 14 дней» — нужен булев ответ, не дата.
- `GetStaleProjects`: джоба `ProjectPerformCloseJob` (ежесуточная) и админская страница.
  Порядок по дате нужен только для показа на админской странице; точная дата — для расчёта
  даты закрытия.
- `GetBlockedProjects`: админская страница, порядок по имени, дата — только показ.
  Заблокированных проектов на проде 108.
- `GetKogdaIgraMissingGames`: точная дата в предикате, но только для активных проектов
  без актуальной КИ-привязки.

## Цели

- Убрать агрегацию шести таблиц целиком со всех путей; в первую очередь с главной страницы
  и списка игр.
- Не менять наблюдаемое поведение (состав выборок, сортировки, показываемые даты).

## Не-цели

- Денормализация (`Projects.LastActivityAt`) — отложено; возможный следующий шаг, если
  понадобится сортировка по активности. Меняет DataModel, требует отдельного согласования.
- Кэширование списков — после оптимизации запросы лёгкие, кэш избыточен.
- Переделка `GetPersonalizedProjectsBySpecification` (там своя проблема — `Compile()`
  предикатов) — не входит.

## Выбранный подход

Вариант «убрать лишнее + композитные индексы» (выбран пользователем из четырёх:
только переписывание запросов / + индексы / денормализация / только анализ).

### 1. Базовый примитив: агрегация по списку проектов

`GetProjectWithLastUpdateQuery` получает параметр `IReadOnlyCollection<int> projectIds`;
каждый из шести подзапросов начинается с `Where(e => projectIds.Contains(e.ProjectId))`
до группировки. Пустой список — пустой результат без обращения к БД. SQL агрегирует только
строки нужных проектов (seek по `IX_ProjectId`, а после п. 5 — по композитному индексу).

### 2. Горячие списки без даты

`GetProjectListInternal` теряет join с агрегацией; из `ProjectListProjection` и
`ProjectShortInfo` (`src/JoinRpg.DomainTypes/ProjectMetadata/ProjectShortInfo.cs`) уходит
поле `LastUpdatedAt`. Потребители даты переводятся на новый метод репозитория:

```csharp
Task<IReadOnlyDictionary<ProjectIdentification, DateOnly>> GetLastUpdateDates(
    IReadOnlyCollection<ProjectIdentification> projectIds);
```

Реализация — примитив из п. 1. Потребители:

- `ProjectListViewService.GetProjectsForAdmin` (`src/Web/JoinRpg.WebPortal.Managers/Projects/ProjectListViewService.cs`) —
  догружает даты для показанных в гриде проектов. Проекты без строк активности сейчас
  выпадают из грида (inner join) — поведение сохраняем: фильтруем по наличию даты.

Замечание про состав выборок: текущий inner join к агрегации теоретически отфильтровывает
проекты совсем без строк активности во всех шести таблицах. Проверка на проде (2026-12-02)
показала, что таких проектов **нет** (каждый проект создаётся с корневой группой персонажей —
`ProjectService`), поэтому удаление join из `GetProjectListInternal` состав списков
(главная, выпадающие списки, x-game-api) фактически не меняет. Инвариант подтверждён
данными, но не enforced — в гриде фильтр сохраняем как дешёвую страховку.
- Интеграционные сценарии `RestoredFinanceOperationsScenario` и `RestoredClaimCommentsScenario`
  (проверяют, что восстановление двигает дату активности) — переходят на `GetLastUpdateDates`.

`JoinRpg.DomainTypes` не является NuGet-пакетом, изменение `ProjectShortInfo` внешних
потребителей не ломает.

### 3. Пороговые проверки → EXISTS

В рекламных выборках условие `update.LastUpdated >= staleThreshold` заменяется на дизъюнкцию
шести `Any` по тем же таблицам и колонкам (`Ctx.Set<T>().Any(e => e.ProjectId == project.ProjectId
&& e.<дата> >= staleThreshold)`). `MAX >= t` ⟺ `EXISTS (строка >= t)` — семантика эквивалентна,
включая проекты совсем без строк активности (исключаются в обоих вариантах). Join и агрегация
исчезают, остаются index seeks.

### 4. GetStaleProjects / GetBlockedProjects / GetKogdaIgraMissingGames — две фазы

Общий приём: сначала дешёвый фильтр проектов, потом точные даты примитивом из п. 1 только
для отфильтрованных.

- `GetStaleProjects(inActiveSince)`: фаза 1 — `Active && !IsBlocked` и **ни одна** из шести
  таблиц не имеет строки с датой `>= inActiveSince` (шесть `Any`, отрицание). Фаза 2 — точные
  даты для найденных id; проекты без строк активности отсекаются фазой 2 (inner join, как
  сейчас). Сортировка по дате ascending сохраняется (её видит админская страница).
- `GetBlockedProjects()`: фаза 1 — заблокированные проекты с `KogdaIgraGameDate` (подзапрос
  не меняется). Фаза 2 — даты для их id. Сортировка по имени сохраняется.
- `GetKogdaIgraMissingGames()`: фаза 1 — активные проекты с включённым маппингом и без
  актуальной КИ-игры (SQL-часть предиката без даты). Фаза 2 — даты для кандидатов.
  Условие «обновлялся >60 дней после конца последней игры» вычисляется в памяти обычным
  вычитанием дат — EF6-трансляция больше не нужна. `KogdaIgraMissingGamesPredicate`
  разделяется на SQL-часть (про проект) и in-memory часть (про даты);
  `KogdaIgraMissingGamesPredicateTest` обновляется под новую форму.

### 5. Миграция: композитные индексы

Новая EF6-миграция сырым SQL с `IF NOT EXISTS` — по образцу
`202609271200000_LegalizeCharactersCoveringIndex.cs` (модель и снапшот не меняются):

- `Comments (ProjectId, LastEditTime)`
- `Characters (ProjectId, UpdatedAt)`
- `CharacterGroups (ProjectId, UpdatedAt)`
- `PlotFolders (ProjectId, ModifiedDateTime)`
- `PlotElements (ProjectId, ModifiedDateTime)`
- `Claims (ProjectId, LastUpdateDateTime)`

Индексы обслуживают `EXISTS`-проверки (пп. 3–4) и точечные `MAX` (п. 1): seek вместо скана
строк проекта. Имена — по конвенции `IX_<Table>_ProjectId_<DateColumn>`; имена колонок сверены
с продом: `Comments.LastEditTime`, `Characters.UpdatedAt`, `CharacterGroups.UpdatedAt`,
`PlotFolders.ModifiedDateTime`, `PlotElements.ModifiedDateTime`, `Claims.LastUpdateDateTime`.
Существующие одиночные `IX_ProjectId` не трогаем (на них завязаны FK).

`docs/db-schema.md` не меняется: `DbSchemaDocumentationScenario` сверяет только таблицы
и колонки, индексы в документе не отражаются.

## Что остаётся на усмотрение исполнителя

- Точная форма SQL-части предиката `KogdaIgraMissingGamesPredicate` после разделения.
- Порядок коммитов внутри PR.
- Точные тексты миграции (guard-ы, `Down`).

## Проверка

- Существующие интеграционные сценарии покрывают поведение всех переписываемых методов:
  `BlockedProjectScenario`, `AdvertisementProjectRankingScenario`,
  `NewlyOpenedProjectsDigestScenario`, `AdvertisementRegionFilterScenario`,
  `KogdaIgraMissingGamesScenario`, `RestoredFinanceOperationsScenario`,
  `RestoredClaimCommentsScenario`. Изменение рискованное — прогнать локально через
  `dotnet test src/JoinRpg.IntegrationTest --filter ...` (это разрешённый случай по AGENTS.md).
- Юнит-тесты: `dotnet test src/JoinRpg.Dal.Impl.Test`.
- После деплоя — контрольный запрос из issue #6352 к `sys.dm_exec_query_stats`:
  грант и worker time запроса списка проектов должны исчезнуть из топа.

## PR

Несколько независимых PR (пожелание пользователя): миграция индексов отдельно; рекламные
выборки отдельно; горячие списки + `GetLastUpdateDates` отдельно; stale/blocked и
КИ-пропуски — поверх примитива из PR горячих списков. Нарезка и порядок —
в плане реализации (`docs/superpowers/plans/2026-12-02-project-last-update-optimization.md`).
Миграция обратно совместима (только добавление индексов), порядок выкатки не важен.
