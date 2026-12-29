# Документация проекта Joinrpg.ru

## Основные документы

### Архитектура
- [Структура проекта](structure.md) — обзор архитектуры и слоёв. Читать, если есть вопрос куда добавлять новые классы или возникнет необходимость модифицировать csproj
- [Унификация Telegram-клиента](superpowers/specs/2026-12-01-common-telegram-unification-design.md) — согласованный дизайн общего транспорта, контрактов и адаптации JoinRpg
- [Кто видит сюжеты и вводные](plot-visibility.md) — публикация вводной игрокам и публикация сюжета всей игры — разные вещи. Читать перед любой правкой видимости сюжетов
- [Правила работы с LINQ-запросами](linq-queries.md) — использование Expression и LinqKit
- [Схема базы данных](db-schema.md) — все таблицы, колонки и связи в mermaid-диаграммах по доменам ([как обновлять](db-schema-regenerate.md))

### Разработка
- [Добавление сущностей метаданных проекта](project-entities.md) — пошаговое руководство
- [Миграции Entity Framework](ef-migrations.md) — работа с миграциями EF6
- [Общие шаги для UI-страниц](ui-pages-common.md) — стартовые решения, слои, паттерн Builder
- [Страницы редактирования](editing-pages-guide.md) — Blazor-острова с мутациями
- [Страницы просмотра](view-pages-guide.md) — read-only Blazor-острова
- [Текущий пользователь и права в острове](island-current-user.md) — `CurrentUserState`/`CurrentProjectAccessState` вместо ручек `currentuser`/`canmanagemoney`
- [Стандарты компонентов WebComponents](../src/Common/WebComponents/JoinRpg.Common.WebComponents/STANDARDS.md) — правила для каждого компонента `JoinRpg.Common.WebComponents`: оформление, API, режимы рендеринга, доступность, тесты
- [Контроль ленивых загрузок](lazy-loads-baseline.md) — интеграционные тесты ловят N+1 автоматически, как читать и обновлять снапшот
- [Шрифты](fonts.md) — Roboto лежит в репозитории и раздаётся с нашего сервера, как обновить версию
- [NuGet-пакеты](nuget-packages.md) — какие пакеты публикуются, кто их подключает, как выходит версия и что обновлять при изменениях
- [Правка генератора типизированных Id](source-generator.md) — выкатывается двумя PR и ручной публикацией пакета

### Конфигурация
- [Автоматическая классификация issue](issue-classification.md) — как новым issue ставятся тип и проект, настройка GitHub App
- [Настройка kimi-code](kimi-setup.md) — permission-правила, симлинки `.claude/` → `.agents/`, первый запуск
- [Добавление нового окружения](how-to-add-new-env.md) — настройка сред разработки
- [Тестовые пользователи для локальной разработки](local-dev-test-users.md) — сидинг тестовых аккаунтов и проекта-песочницы, только для локальной БД

### Инфраструктура
- [План миграции: Selectel → Yandex Cloud (декабрь 2026)](plan-2026-12-yc-migration.md) — периметр, фазы, откат; живой план в формате DRP

### Архитектурные решения (ADR)
- [ADR001: Blazor WebAssembly islands](adr001-blazor.md)
- [ADR002: Daily background jobs](adr002-dailyjobs.md)
- [ADR003: Notifications system](adr003-notifications.md)
- [ADR004: OAuth server](adr004-oauth-server.md)
- [ADR005: User blogs](adr005-user-blogs.md)
- [ADR006: Common split](adr006-common-split.md)
- [ADR007: TypedStringValue](adr007-string-value.md)
- [ADR008: Страница просмотра сетки ролей](adr008-roles-list-view-page.md)
- [ADR009: ProjectPropsService — единая точка изменения метаданных проекта](adr009-project-props-service.md)
- [ADR010: Реклама горячих вакансий](adr010-hot-vacancy-advertisement.md)
- [ADR011: Размер payload сетки ролей](adr011-roles-grid-payload.md)
- [ADR012: Доступ к данным проекта из LLM — MCP-сервер и OAuth 2.1](adr012-llm-mcp-access.md)
- [ADR013: CharacterInfo — доменный агрегат персонажа](adr013-character-info.md)
- [ADR014: CharacterPropsService — единая точка изменения персонажей и заявок](adr014-claim-props-service.md)
- [ADR015: типы проживания — настройка проекта внутри ProjectInfo](adr015-accommodation-types-in-project-info.md)
- [ADR016: Переход основной БД с EF6 на EF Core](adr016-efcore-migration.md)
- [ADR017: Тип поля «ссылка на пользователя»](adr017-user-field.md)
- [ADR018: RoomCategoryPlan — доменный агрегат комнат и заселения](adr018-room-category-plan.md)
- [ADR019: Статус, публичность и профиль мастера проекта](adr019-project-master-status.md)
- [ADR020: Разделение типа проживания и категории комнат](adr020-room-category-split.md)
- [ADR021: ClaimInfo — заявка вместе с персонажем и игроком как доменный тип](adr021-claim-info.md)
- [ADR022: Группа проживающих — ссылка из заявки и снимок из плана поселения](adr022-accommodation-group.md)
- [ADR023: Статус проекта «Заблокирован» на время восстановления данных](adr023-project-blocked-status.md)
- [ADR024: Админское слияние двух пользователей](adr024-user-merge.md)
- [ADR025: Админский шлюз к API ПСКБ — список платежей и параметры платежа](adr025-pscb-payments-gateway.md)
- [ADR026: Обсуждение — доменный снимок и Razor-компоненты](adr026-comment-discussion.md)
- [ADR027: Грид заявок мастера на основе кабинета капитана (UnifiedGrid)](adr027-unified-claim-grid.md)
- [ADR028: Автоматическое восстановление потерянных платежей ПСКБ](adr028-pscb-lost-payments-restore.md)
- [ADR029: Вводная «сетка ролей»](adr029-roles-grid-plot-element.md)
- [ADR030: Расходы проекта](adr030-expenses.md)
- [ADR031: Leader election для фоновых сервисов](adr031-leader-election.md)
- [ADR032: Единая реализация URI-локаторов, проверенная роутингом](adr032-single-uri-locator.md)
- [ADR033: Статьи бюджета — расходы и прочие доходы](adr033-budget-incomes.md)
- [ADR034: Баннеры — объявления администрации на всех страницах](adr034-site-banners.md)
- [ADR035: Чтение и поиск сюжетов через MCP](adr035-mcp-plots-read.md)
- [ADR036: Типизированные id в MCP](adr036-mcp-typed-ids.md)
- [ADR037: Кто может менять поле — одна настройка вместо двух флагов](adr037-field-edit-access.md)

## Быстрые ссылки

### Распространённые задачи
- **Добавить новую сущность проекта**: Следуйте [project-entities.md](project-entities.md)
- **Создать миграцию**: Смотрите [ef-migrations.md](ef-migrations.md)

### Команды
```bash
# Применить миграции
dotnet run --project src/Joinrpg.Dal.Migrate

# Проверить стиль кода
dotnet format --verify-no-changes --severity error

# Запустить тесты
dotnet test
```

## Обновление документации

При добавлении нового функционала или обнаружении проблем:

1. Определите, нужно ли создать новый документ или дополнить существующий
2. Следуйте стилю существующих документов (кратко, по-русски, с примерами кода)
3. Добавьте ссылку в этот README
4. Убедитесь, что документация актуальна для текущей версии кода

## Стиль документации

- Пишите на русском языке
- Используйте практические примеры из кода проекта
- Включайте команды для выполнения задач
- Упоминайте типичные проблемы и их решения
- Ссылайтесь на конкретные файлы и строки кода
