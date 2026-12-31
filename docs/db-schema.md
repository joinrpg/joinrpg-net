# Схема базы данных

Обзор схемы основной БД joinrpg.ru. Источник истины — классы в `src/JoinRpg.DataModel`
и fluent-конфигурация в [`src/JoinRpg.Dal.Impl/MyDbContext.cs`](../src/JoinRpg.Dal.Impl/MyDbContext.cs).
Основная БД — **MS SQL Server, Entity Framework 6** (не EF Core). Миграции —
`src/JoinRpg.Dal.Impl/Migrations`, см. [ef-migrations.md](ef-migrations.md).

Помимо основной БД есть две отдельные PostgreSQL-БД на EF Core — очередь уведомлений
и трекинг ночных джоб, они описаны [в конце](#отдельные-бд-postgresql).

> **Документ поддерживается вручную.** Как его перегенерировать после изменения модели —
> см. [db-schema-regenerate.md](db-schema-regenerate.md).

## Как читать

Схема большая (≈40 таблиц), поэтому она разложена на **обзорную карту** и **диаграммы по доменам**
с полным составом полей. Соглашения:

* Имена таблиц — фактические имена в БД (`dbo.*`), имена полей — фактические колонки.
* `PK` / `FK` / `UK` — первичный ключ / внешний ключ / уникальный индекс.
* Комплексные типы EF6 (`MarkdownDbValue`, `IntList`) раскладываются в колонки
  `{Property}_Contents` и `{Property}_ListIds` — так они и показаны.
* Почти все FK на `Projects`/`Users` — с `NO ACTION` (каскад выключен явно, см. `ConfigureCascadeDeleteOff`).
  На диаграммах каскадность не отражена, чтобы не удваивать число линий.
* **Связи с `Projects` на доменных диаграммах не рисуются.** Договорённость: всё, у чего есть
  колонка `ProjectId`, принадлежит проекту — иначе в каждую диаграмму приходило бы по 3–7 линий
  в одну точку. Сами связи видны на обзорной карте и в домене 1, где проект — предмет диаграммы.
* **Связи с `Users` оставлены только смысловые** — игрок заявки, автор комментария.
  Ответственный мастер, создатель, изменивший — это те же колонки `*UserId` в блоке таблицы,
  линию на `Users` они не получают. Полная картина по пользователю — в домене 8.
* Показаны все колонки, которые реально есть в базе, — включая осиротевшие: колонка осталась
  от старой миграции, а модель её уже не отображает. Такие помечены `legacy` в комментарии.
* Сверка документа с реальной схемой автоматическая — тест `DbSchemaDocumentationScenario`
  в `JoinRpg.IntegrationTest` поднимает базу миграциями и сравнивает её с этим файлом.

---

## Обзорная карта

Только «хабовые» таблицы и связи между доменами. Поля опущены.

```mermaid
erDiagram
    Projects ||--|| ProjectDetails : "1:1 настройки"
    Projects ||--o{ ProjectAcls : "права мастеров"
    Projects ||--o{ ProjectFields : "поля"
    Projects ||--o{ CharacterGroups : "дерево групп"
    Projects ||--o{ Characters : "роли"
    Projects ||--o{ Claims : "заявки"
    Projects ||--o{ PlotFolders : "сюжеты"
    Projects ||--o{ PaymentTypes : "типы оплаты"
    Projects ||--o{ ProjectAccommodationTypes : "поселение"
    Projects ||--o{ ProjectRoomCategories : "категории комнат"
    Projects }o--o{ KogdaIgraGames : "привязка к КогдаИгре"

    Users ||--o{ ProjectAcls : "мастер в проектах"
    Users ||--o{ Claims : "игрок"
    Users ||--o{ Comments : "автор"

    Characters ||--o{ Claims : "заявки на роль"
    Characters |o--o| Claims : "ApprovedClaim"
    CharacterGroups ||--o{ ForumThreads : "форум группы"

    Claims ||--|| CommentDiscussions : "обсуждение"
    Claims ||--o{ FinanceOperations : "платежи"
    Claims |o--o| AccommodationRequests : "поселение"

    CommentDiscussions ||--o{ Comments : "комментарии"
    Comments ||--o| FinanceOperations : "1:1 финоперация"

    PlotFolders ||--o{ PlotElements : "элементы"
    PlotElements }o--o{ Characters : "адресаты"
    PlotElements }o--o{ CharacterGroups : "адресаты"

    ProjectFields ||--o{ ProjectFieldDropdownValues : "варианты"
    ProjectRoomCategories ||--o{ ProjectAccommodationTypes : "типы поселения"
    ProjectRoomCategories ||--o{ ProjectAccommodations : "комнаты"
    AccommodationRequests }o--o| ProjectAccommodations : "размещение"
```

Ключевая особенность модели: **значения полей персонажей и заявок не нормализованы** —
они лежат JSON-ом в `Characters.JsonData` / `Claims.JsonData`, а `ProjectFields` описывает
только метаданные полей. Точно так же денормализовано дерево групп: родители хранятся
строкой id через запятую в `ParentGroupsImpl_ListIds` (с 2016 года, миграция `NewParentGroups`),
а не таблицей связи.

---

## 1. Проект и его настройки

```mermaid
erDiagram
    Projects {
        int ProjectId PK
        string ProjectName
        datetime CreatedDate
        bool Active
        bool IsAcceptingClaims
        datetime ClaimsOpenedDate "дата первого открытия заявок, NULL — ещё не открывались"
        bool IsBlocked "заблокирован на время восстановления данных, ADR023"
        datetime CharacterTreeModifiedAt "obsolete, заменяется версией метаданных"
    }

    ProjectDetails {
        int ProjectId PK "он же FK на Projects, 1:1"
        string ClaimApplyRules_Contents "markdown"
        string ProjectAnnounce_Contents "markdown"
        bool IsPublicProject
        bool EnableManyCharacters
        bool AutoAcceptClaims
        bool PublishPlot "сюжет всей игры опубликован для всех"
        bool ScheduleEnabled
        bool EnableCheckInModule
        bool CheckInProgress
        bool EnableAccommodation
        bool AccommodationInvitesEnabled
        bool FinanceWarnOnOverPayment
        bool PreferentialFeeEnabled
        string PreferentialFeeConditions_Contents "markdown"
        int CharacterNameField_ProjectFieldId FK "null = имя игрока"
        int CharacterDescription_ProjectFieldId FK "null = нет описания"
        int DefaultTemplateCharacterId FK "шаблон новой роли"
        int DefaultProjectRolesListId FK "сетка ролей по умолчанию"
        int ClonedFromProjectId FK "откуда клонирован"
        enum ProjectCloneSettings
        bool DisableKogdaIgraMapping
        string FieldsOrdering "порядок полей, строка id"
        string PlotFoldersOrdering
        string MastersOrdering "порядок мастеров, строка ProjectAclId"
        enum RequireRealName "MandatoryStatus"
        enum RequireTelegram
        enum RequireVkontakte
        enum RequirePhone
        enum RequirePassport
        enum RequireRegistrationAddress
        enum RequireBirthDate "дата рождения — защищённые данные, как паспорт"
        string TimeZoneId "IANA-пояс, по умолчанию Europe/Moscow"
    }

    ProjectAcls {
        int ProjectAclId PK
        int ProjectId FK
        int UserId FK
        guid Token "токен-приглашение мастера"
        bool IsOwner
        bool CanGrantRights
        bool CanChangeFields
        bool CanChangeProjectProperties
        bool CanManageClaims
        bool CanEditRoles
        bool CanManageMoney
        bool CanSendMassMails
        bool CanManagePlots
        bool CanManageAccommodation
        bool CanSetPlayersAccommodations
        enum Status "ProjectAclStatus: Active, Removed"
        bool IsPublic "показывать немастерам"
        string Role "роль мастера, обязательна"
        string Description_Contents "markdown"
        string ExternalKeysJson "ключи для внешних приложений, JSON-массив строк"
    }

    CaptainAccessRuleEntities {
        int CaptainAccessRuleEntityId PK
        int ProjectId FK
        int CharacterGroupId FK "группа, которой командует капитан"
        int CaptainUserId FK
        bool CanApprove
    }

    ProjectRolesLists {
        int ProjectRolesListId PK
        int ProjectId FK
        string Name
        int CharacterGroupId FK "корень сетки, null = весь проект"
        bool PublicMode
        string FieldsImpl_ListIds "показываемые поля, строка id"
        enum ContactsColumn "ProjectRolesListVisibilityMode"
        enum GroupsColumn
        enum GroupsViewMode "RolesGridGroupsViewMode"
        enum ShowRolesFilter
        enum PlayerAvatar "PlayerAvatarMode"
    }

    ProjectBadgeTemplates {
        int ProjectBadgeTemplateId PK
        int ProjectId FK
        string Name
        int WidthMm
        int HeightMm
        string BackgroundUrl "внешняя ссылка на фон, null = без фона"
        string LinesJson "строки бейджа JSON-ом, формат — ProjectBadgeTemplate.Lines"
        bool IsActive "удалённый шаблон выключается, можно восстановить"
        datetime CreatedAt
        int CreatedById FK
        datetime UpdatedAt
        int UpdatedById FK
    }

    GameReport2DTemplate {
        int GameReport2DTemplateId PK
        string GameReport2DTemplateName
        int ProjectId FK
        int FirstCharacterGroupId FK "ось X"
        int SecondCharacterGroupId FK "ось Y"
        datetime CreatedAt
        int CreatedById FK
        datetime UpdatedAt
        int UpdatedById FK
    }

    KogdaIgraGames {
        int KogdaIgraGameId PK "ид на стороне КогдаИгры, не автоинкремент"
        string Name
        bool Active
        string RegionName
        int RegionId "субрегион проведения (sub_region_id КогдаИгры); null = неизвестен"
        datetime Begin
        datetime End
        string MasterGroupName
        string SiteUri
        string VkClub
        string LjComm
        string TelegramChannel
        int Status "код статуса игры на КогдаИгре; null = неизвестен"
        string JsonGameData "сырой ответ КогдаИгры"
        datetimeoffset UpdateRequestedAt "UpdateRequestedAt больше LastUpdatedAt = пора обновить"
        datetimeoffset LastUpdatedAt
    }

    KogdaIgraGameProjects {
        int KogdaIgraGame_KogdaIgraGameId PK "FK"
        int Project_ProjectId PK "FK"
    }

    AdvertisementLogEntries {
        int AdvertisementLogEntryId PK
        int ScheduleId FK "FK на AdvertisementSchedules"
        int Method "канал"
        int ProjectId FK
        int CharacterId FK "null = реклама игры, не роли"
        int Status
        datetimeoffset SentAt
    }

    AdvertisementChannels {
        int AdvertisementChannelId PK
        string Name "nvarchar(256)"
        int ProjectId FK "null = глобальный канал"
        int Kind "тип канала: 1 = Telegram"
        string SettingsJson "настройки канала JSON-ом, формат зависит от Kind (chat id и тема форума для Telegram)"
        bool IsActive
    }

    AdvertisementSchedules {
        int AdvertisementScheduleId PK
        int AdvertisementChannelId FK
        int Method "1 = SingleHotRole, 2 = NewlyOpenedProjectsDigest"
        int DaysOfWeekMask "битовая маска дней недели: Monday = 2, Wednesday = 8, каждый день = 127"
        string RegionsFilter "null = без фильтра по регионам"
        bool IsActive
    }

    Projects ||--|| ProjectDetails : ""
    Projects ||--o{ ProjectAcls : ""
    Projects ||--o{ CaptainAccessRuleEntities : ""
    Projects ||--o{ ProjectRolesLists : ""
    Projects ||--o{ ProjectBadgeTemplates : ""
    Projects ||--o{ GameReport2DTemplate : ""
    Projects ||--o{ AdvertisementLogEntries : ""
    Projects ||--o{ AdvertisementChannels : ""
    AdvertisementChannels ||--o{ AdvertisementSchedules : ""
    AdvertisementSchedules ||--o{ AdvertisementLogEntries : ScheduleId
    Projects ||--o{ KogdaIgraGameProjects : ""
    KogdaIgraGames ||--o{ KogdaIgraGameProjects : ""
    ProjectDetails }o--o| Projects : "ClonedFromProject"
```

`ProjectAcls.Token` — токен-приглашение мастера, генерируется при создании записи.
Снятый мастер не удаляется, а получает `Status = Removed` и доступа не даёт ([ADR019](adr019-project-master-status.md)),
поэтому пара `(ProjectId, UserId)` уникальна — индекс `IX_ProjectAcl_ProjectId_UserId`.
`CaptainAccessRuleEntities` — отдельный от ACL механизм: капитан группы, который может
согласовывать заявки в свою группу. Таблица `AdvertisementLogEntries` отображается
с класса `AdvertisementLogEntryEntity` (имя таблицы задано явно в `MyDbContext`).
Каналы и расписания рекламы — `AdvertisementChannels`/`AdvertisementSchedules` (ADR010 §2);
на расписания 1–4 ссылается `AdvertisementLogEntries.ScheduleId` (FK на `AdvertisementSchedules`),
поэтому их Id закреплены бэкфиллом миграции `AddAdvertisementChannelsAndSchedules`.

---

## 2. Метаданные полей

```mermaid
erDiagram
    ProjectFields {
        int ProjectFieldId PK
        int ProjectId FK
        string FieldName
        enum FieldType "ProjectFieldType: String, Text, Dropdown, Multiselect, Number, Checkbox, Header и др."
        enum FieldBoundTo "Character или Claim"
        enum MandatoryStatus "Optional, Recommended, Required"
        string Description_Contents "markdown, для игрока"
        string MasterDescription_Contents "markdown, для мастера"
        bool IsPublic
        bool CanPlayerView
        enum EditAccess "кто меняет значение: MasterOnly, PlayerAfterApproval, Player"
        bool CanPlayerEdit "legacy, заменена на EditAccess"
        bool IsActive "soft-delete"
        bool WasEverUsed "если true, физически удалить нельзя"
        bool ValidForNpc
        bool IncludeInPrint
        bool ShowOnUnApprovedClaims "legacy, заменена на EditAccess"
        int Price "цена поля, участвует в расчёте взноса"
        string ValuesOrdering "порядок вариантов, строка id"
        int CharacterGroupId FK "спецгруппа: заполнил поле — попал в группу"
        string ProgrammaticValue "внешний код для интеграций"
        string AviableForImpl_ListIds "группы, для которых поле доступно"
        datetime CreatedAt
        int CreatedById FK
        datetime UpdatedAt "правка вариантов тоже обновляет"
        int UpdatedById FK
    }

    ProjectFieldDropdownValues {
        int ProjectFieldDropdownValueId PK
        int ProjectFieldId FK
        int ProjectId FK
        string Label
        string Description_Contents "markdown"
        string MasterDescription_Contents "markdown"
        int Price "цена варианта"
        bool PlayerSelectable
        bool IsActive "soft-delete"
        bool WasEverUsed
        int CharacterGroupId FK "спецгруппа варианта"
        string ProgrammaticValue
    }

    ProjectFields ||--o{ ProjectFieldDropdownValues : "варианты"
    ProjectFields }o--o| CharacterGroups : "спецгруппа"
    ProjectFieldDropdownValues }o--o| CharacterGroups : "спецгруппа"
```

Самих **значений** полей в схеме нет: они в `Characters.JsonData` и `Claims.JsonData`
(словарь `ProjectFieldId → значение`). Поэтому изменение метаданных поля не требует
миграции данных, но и запросить «все персонажи со значением X» SQL-ом напрямую нельзя.

`ProjectFields.CanPlayerEdit` и `ShowOnUnApprovedClaims` код больше не читает и не пишет: их значения
застыли на момент выкатки релиза с `EditAccess`, у созданных после неё полей там `0`. Колонки удалит отдельная миграция, когда релиз
с `EditAccess` закрепится на проде ([ADR037](adr037-field-edit-access.md), §6).

---

## 3. Персонажи, группы, заявки

```mermaid
erDiagram
    CharacterGroups {
        int CharacterGroupId PK
        int ProjectId FK
        string CharacterGroupName
        bool IsRoot "корень дерева, ровно один на проект"
        bool IsSpecial "спецгруппа поля или варианта"
        bool IsPublic
        bool IsActive "soft-delete"
        string Description_Contents "markdown"
        string ParentGroupsImpl_ListIds "родители, строка id через запятую"
        int ResponsibleMasterUserId FK
        string ChildCharactersOrdering
        string ChildGroupsOrdering
        datetime CreatedAt
        int CreatedById FK
        datetime UpdatedAt
        int UpdatedById FK
    }

    Characters {
        int CharacterId PK
        int ProjectId FK
        string CharacterName
        enum CharacterType "Player, NonPlayer, Slot"
        string JsonData "значения полей персонажа"
        string Description_Contents "markdown, только в дереве ролей"
        string ParentGroupsImpl_ListIds "группы персонажа, строка id"
        bool IsPublic
        bool IsActive "soft-delete"
        bool IsHot "горячая вакансия (ADR010)"
        bool InGame "играет прямо сейчас"
        bool HidePlayerForCharacter
        bool AutoCreated
        bool IsAcceptingClaims "игрок может подать заявку сам; у NPC всегда 0"
        int ApprovedClaimId FK "принятая заявка"
        int CharacterSlotLimit "для CharacterType = Slot"
        int OriginalCharacterSlot_CharacterId FK "из какого слота создан"
        string PlotElementOrderData
        datetime CreatedAt
        int CreatedById FK
        datetime UpdatedAt
        int UpdatedById FK
    }

    Claims {
        int ClaimId PK
        int ProjectId FK
        int CharacterId FK "корень агрегата — Character (ADR014)"
        int PlayerUserId FK
        enum ClaimStatus "AddedByUser, AddedByMaster, Discussed, Approved, CheckedIn, DeclinedByUser, DeclinedByMaster, OnHold"
        enum ClaimDenialStatus "ClaimDenialReason, null если не отказана"
        string JsonData "значения полей заявки"
        int CommentDiscussionId FK "1:1 обсуждение"
        int ResponsibleMasterUserId FK
        datetime CreateDate
        datetime LastUpdateDateTime
        datetime PlayerAcceptedDate
        datetime PlayerDeclinedDate
        datetime MasterAcceptedDate
        datetime MasterDeclinedDate
        datetime CheckInDate
        datetimeoffset LastMasterCommentAt
        int LastMasterCommentBy_Id FK
        datetimeoffset LastVisibleMasterCommentAt
        int LastVisibleMasterCommentBy_Id FK
        datetimeoffset LastPlayerCommentAt
        int CurrentFee "взнос, выставленный мастером вручную; null = из ProjectFeeSettings"
        bool PreferentialFeeUser
        bool PlayerAllowedSenstiveData "игрок открыл запрошенные защищённые данные"
        int AccommodationRequest_Id FK
    }

    Characters ||--o{ Claims : "CharacterId"
    Characters |o--o| Claims : "ApprovedClaimId"
    Characters |o--o| Characters : "OriginalCharacterSlot"
    Users ||--o{ Claims : "PlayerUserId"
    CommentDiscussions ||--|| Claims : ""
```

Дерево групп и принадлежность персонажей группам — **не FK**, а строки id
(`ParentGroupsImpl_ListIds`). Ссылочной целостности на уровне БД тут нет,
за консистентностью следит домен; актуальное дерево читается через
`IProjectMetadataRepository` (кешируется на запрос).

Ссылок на `Users`, кроме игрока заявки, тут четыре, и линиями они не нарисованы:
`Claims.ResponsibleMasterUserId` и `CharacterGroups.ResponsibleMasterUserId` —
ответственный мастер, `CreatedById` / `UpdatedById` — аудит.

---

## 4. Сюжеты

```mermaid
erDiagram
    PlotFolders {
        int PlotFolderId PK
        int ProjectId FK
        string MasterTitle
        string MasterSummary_Contents "краткое содержание сюжета, markdown; только мастерам, всем — вместе с сюжетом игры (PublishPlot)"
        string TodoField "пока не пусто — папка не завершена"
        string ElementsOrdering "TODO, не используется"
        bool IsActive "soft-delete"
        datetime CreatedDateTime
        datetime ModifiedDateTime
    }

    PlotElements {
        int PlotElementId PK
        int ProjectId FK
        int PlotFolderId FK
        enum ElementType "PlotElementType: RegularPlot, Handout, RoleGrid"
        bool IsCompleted
        bool IsMasterOnly "мастерский текст: игрокам не виден, всем — при PublishPlot"
        bool IsActive "soft-delete"
        int Published "опубликованная игрокам версия текста; null = не опубликовано"
        int ProjectRolesListId "ссылка на сетку ролей для RoleGrid; мягкая, без FK (ADR029)"
        datetime CreatedDateTime
        datetime ModifiedDateTime
    }

    PlotElementTexts {
        int PlotElementId PK "составной ключ"
        int Version PK "составной ключ"
        string Content_Contents "markdown"
        string TodoField
        int AuthorUserId FK
        datetime ModifiedDateTime
    }

    PlotElementCharacters {
        int PlotElement_PlotElementId PK "FK"
        int Character_CharacterId PK "FK"
    }

    PlotElementCharacterGroups {
        int PlotElement_PlotElementId PK "FK"
        int CharacterGroup_CharacterGroupId PK "FK"
    }

    ProjectItemTags {
        int ProjectItemTagId PK
        string TagName UK "уникален глобально, max 400"
    }

    PlotFolderProjectItemTags {
        int PlotFolder_PlotFolderId PK "FK"
        int ProjectItemTag_ProjectItemTagId PK "FK"
    }

    PlotFolders ||--o{ PlotElements : ""
    PlotElements ||--o{ PlotElementTexts : "версии текста"
    PlotElements ||--o{ PlotElementCharacters : ""
    Characters ||--o{ PlotElementCharacters : ""
    PlotElements ||--o{ PlotElementCharacterGroups : ""
    CharacterGroups ||--o{ PlotElementCharacterGroups : ""
    PlotFolders ||--o{ PlotFolderProjectItemTags : ""
    ProjectItemTags ||--o{ PlotFolderProjectItemTags : ""
```

Текст элемента сюжета вынесен в отдельную таблицу с версионированием
(`PlotElementTexts`, ключ `PlotElementId + Version`) — чтобы грузить пачку элементов
без текстов. `PlotElements.Published` указывает на опубликованную версию, автор версии —
`PlotElementTexts.AuthorUserId` (линией на `Users` не нарисован).

---

## 5. Комментарии и форум

```mermaid
erDiagram
    CommentDiscussions {
        int CommentDiscussionId PK
        int ProjectId FK
    }

    Comments {
        int CommentId PK
        int ProjectId FK
        int CommentDiscussionId FK
        int ParentCommentId FK "ответ на комментарий"
        int AuthorUserId FK
        datetime CreatedTime "в модели CreatedAt"
        datetime LastEditTime
        bool IsCommentByPlayer
        bool IsVisibleToPlayer "дочерний не может быть видимее родителя"
        enum ExtraAction "CommentExtraAction: смена статуса, финансы и т.п."
    }

    CommentTexts {
        int CommentId PK "он же FK, 1:1"
        string Text_Contents "markdown"
    }

    ForumThreads {
        int ForumThreadId PK
        int ProjectId FK
        int CharacterGroupId FK "форум привязан к группе"
        int CommentDiscussionId FK "1:1 обсуждение"
        string Header
        int AuthorUserId FK
        bool IsVisibleToPlayer
        datetime CreatedAt
        datetime ModifiedAt
    }

    UserForumSubscriptions {
        int UserForumSubscriptionId PK
        int ForumThreadId FK
        int UserId FK
    }

    ReadCommentWatermarks {
        int ReadCommentWatermarkId PK
        int ProjectId FK
        int UserId FK
        int CommentDiscussionId FK
        int CommentId FK "до какого комментария дочитано"
    }

    CommentDiscussions ||--o{ Comments : ""
    Comments ||--|| CommentTexts : ""
    Comments |o--o{ Comments : "ParentComment"
    CommentDiscussions ||--|| ForumThreads : ""
    CharacterGroups ||--o{ ForumThreads : ""
    ForumThreads ||--o{ UserForumSubscriptions : ""
    CommentDiscussions ||--o{ ReadCommentWatermarks : ""
    Comments ||--o{ ReadCommentWatermarks : ""
    Users ||--o{ Comments : "AuthorUserId"
```

`CommentDiscussions` — общая сущность обсуждения: ровно одно у каждой заявки
и ровно одно у каждой ветки форума. Текст комментария вынесен в `CommentTexts`
по той же причине, что и текст сюжета: комментарии часто грузят пачкой
(анализ финансов, поиск проблем), а текст нужен только на странице заявки.
Подписки на форум (`UserForumSubscriptions`) в коде пока никогда не создаются.

---

## 6. Финансы

```mermaid
erDiagram
    FinanceOperations {
        int CommentId PK "первичный ключ = Id комментария, 1:1 с Comments"
        int ProjectId FK
        int ClaimId FK
        int MoneyAmount "знак зависит от OperationType"
        enum OperationType "FinanceOperationType: Submit, Online, Refund, TransferTo, TransferFrom, PreferentialFeeRequest"
        enum State "FinanceOperationState: Proposed, Approved, Declined"
        int PaymentTypeId FK "обязателен для Submit, Online, Refund"
        int LinkedClaimId FK "для переводов между заявками"
        int RefundedOperationId FK "какую операцию вернули"
        int RecurrentPaymentId FK
        string ReccurrentPaymentInstanceToken "YYYYMM, уникальность списания"
        datetime OperationDate
        datetime Created
        datetime Changed
    }

    FinanceOperationBankDetails {
        int CommentId PK "он же FK на FinanceOperations, 1:1"
        string BankOperationKey "id операции в банке"
        string BankRefundKey "id возврата в банке"
        string QrCodeLink
        string QrCodeMeta
    }

    PaymentTypes {
        int PaymentTypeId PK
        int ProjectId FK
        string Name
        enum TypeKind "PaymentTypeKind: Custom, Cash, Online, OnlineSubscription"
        int UserId FK "ответственный мастер"
        bool IsActive "только soft-delete, физически не удаляется"
        bool IsDefault
        string PaymentLink "ссылка на внешнюю страницу оплаты, nullable"
        enum LinkKind "PaymentLinkKind: Redirect"
        string Description "описание способа оплаты для игрока, nullable"
    }

    ProjectFeeSettings {
        int ProjectFeeSettingId PK
        int ProjectId FK
        int Fee
        int PreferentialFee
        datetime StartDate "взнос действует с этой даты"
    }

    RecurrentPayments {
        int RecurrentPaymentId PK
        int ProjectId FK
        int ClaimId FK
        int PaymentTypeId FK
        enum Status "RecurrentPaymentStatus"
        int PaymentAmount "сумма первого платежа"
        int PaymentId
        string BankRecurrencyToken
        string BankParentPayment "Id финоперации с ведущими нулями"
        datetimeoffset CreateDate
        datetimeoffset CloseDate
    }

    MoneyTransfers {
        int Id PK
        int ProjectId FK
        int SenderId FK "мастер-отправитель"
        int ReceiverId FK "мастер-получатель"
        int Amount
        enum ResultState "MoneyTransferState"
        datetimeoffset OperationDate
        datetimeoffset Created
        int CreatedById FK
        datetimeoffset Changed
        int ChangedById FK
    }

    TransferTexts {
        int MoneyTransferId PK "он же FK, 1:1"
        string Text_Contents "markdown"
    }

    BudgetItems {
        int BudgetItemId PK
        int ProjectId FK
        string Name
        string Description_Contents "markdown, null = без описания"
        int MasterId FK "мастер, понёсший расход"
        int CategoryId FK
        string CategoryPathImpl_ListIds "снапшот пути категорий (IntList), id от корня до листа"
        int PlannedQuantity
        decimal(18,2) PlannedPrice "цена за единицу в рублях"
        int ActualQuantity "null = расход только спланирован"
        decimal(18,2) ActualPrice
        datetime OccurredAt "дата статьи (у расхода — дата траты), null = не указана"
        enum State "BudgetItemState: Proposed / Approved / Rejected (у дохода — удалён)"
        enum Kind "BudgetItemKind: Expense = 0 / Income = 1, не меняется"
        datetime CreatedAt
        int CreatedById FK
        datetime UpdatedAt
        int UpdatedById FK
    }

    BudgetCategories {
        int BudgetCategoryId PK
        int ProjectId FK
        string Name
        int ParentCategoryId FK "null = корень"
        string ParentCategoriesImpl_ListIds "путь от корня до родителя (IntList)"
        bool IsActive
        enum Kind "BudgetItemKind: деревья расходов и доходов раздельны"
    }

    BudgetItemApprovals {
        int BudgetItemApprovalId PK
        int BudgetItemId FK
        enum State "BudgetItemState, в которое перевели"
        int ApprovedById FK "финансовый администратор"
        datetime Timestamp
        string Comment_Contents "markdown, null = без комментария"
    }

    Comments ||--|| FinanceOperations : "CommentId"
    FinanceOperations ||--o| FinanceOperationBankDetails : ""
    Claims ||--o{ FinanceOperations : ""
    Claims |o--o{ FinanceOperations : "LinkedClaim"
    FinanceOperations |o--o{ FinanceOperations : "RefundedOperation"
    PaymentTypes |o--o{ FinanceOperations : ""
    RecurrentPayments |o--o{ FinanceOperations : ""
    Claims ||--o{ RecurrentPayments : ""
    PaymentTypes ||--o{ RecurrentPayments : ""
    MoneyTransfers ||--|| TransferTexts : ""
    Projects ||--o{ BudgetItems : ""
    Projects ||--o{ BudgetCategories : ""
    BudgetItems ||--o{ BudgetItemApprovals : ""
    BudgetCategories |o--o{ BudgetCategories : "ParentCategory"
    BudgetItems }o--|| BudgetCategories : "CategoryId"
```

Главная неочевидность: **у `FinanceOperations` первичный ключ — `CommentId`**.
Каждая финансовая операция физически является комментарием к заявке, отдельного
автоинкрементного Id у неё нет. `FinanceOperationBankDetails` продолжает ту же
1:1-цепочку по тому же ключу.

Взнос игрока считается так: `Claims.CurrentFee`, если он задан вручную; иначе
подходящая по дате запись `ProjectFeeSettings`; плюс сумма цен заполненных полей
(`ProjectFields.Price`, `ProjectFieldDropdownValues.Price`).

`MoneyTransfers` — перевод денег между мастерами, к заявкам не привязан: четыре ссылки
на `Users` (`SenderId`, `ReceiverId`, `CreatedById`, `ChangedById`) видны в блоке таблицы,
линиями не нарисованы. Там же ответственный мастер типа оплаты — `PaymentTypes.UserId`.

`BudgetItems` — статьи бюджета проекта: расходы ([ADR030](adr030-expenses.md)) и прочие доходы
([ADR033](adr033-budget-incomes.md)), вид — `Kind`; у категорий тот же `Kind`, деревья расходов и
доходов не пересекаются. План (`PlannedQuantity × PlannedPrice`)
и позже факт (`ActualQuantity × ActualPrice`, оба null, пока статья только спланирована). Согласование
расхода — состояние `State` плюс история в `BudgetItemApprovals`; доход согласования не проходит, он сразу
`Approved`, а мягкое удаление переводит его в `Rejected` с записью в `BudgetItemApprovals`. У статьи —
снапшот пути категорий (`CategoryPathImpl_ListIds`), по нему грид фильтрует поддерево без рекурсивных
запросов; `BudgetItems.MasterId` — мастер, понёсший расход или получивший доход (линией не нарисован,
как у MoneyTransfers).

---

## 7. Поселение

```mermaid
erDiagram
    ProjectRoomCategories {
        int Id PK
        int ProjectId FK
        string Name "категория комнат, пул для типов поселения"
    }

    ProjectAccommodationTypes {
        int Id PK
        int ProjectId FK
        int RoomCategoryId FK "из какой категории селится"
        string Name
        string Description_Contents "markdown"
        int Cost
        int Capacity "сколько селим в комнату по этому типу"
        bool IsPlayerSelectable
        bool IsInfinite "гостевое поселение: без комнат и лимита мест (#1945)"
        bool IsAutoFilledAccommodation "не реализовано"
    }

    ProjectAccommodations {
        int Id PK
        int ProjectId FK
        int RoomCategoryId FK
        string Name "имя конкретной комнаты"
    }

    AccommodationRequests {
        int Id PK
        int ProjectId FK
        int AccommodationTypeId FK "какой тип хотят"
        int AccommodationId FK "куда поселили, null = ещё нет"
        enum IsAccepted "InviteState"
    }

    AccommodationInvites {
        int Id PK
        int ProjectId FK
        int FromClaimId FK "кто приглашает"
        int ToClaimId FK "кого приглашают"
        enum IsAccepted "InviteState"
        enum ResolveDescription "почему принято или отклонено"
    }

    ProjectRoomCategories ||--o{ ProjectAccommodationTypes : "типы поселения"
    ProjectRoomCategories ||--o{ ProjectAccommodations : "комнаты"
    ProjectAccommodationTypes ||--o{ AccommodationRequests : "желающие"
    ProjectAccommodations |o--o{ AccommodationRequests : "жильцы"
    AccommodationRequests |o--o{ Claims : "Subjects, через Claims.AccommodationRequest_Id"
    Claims ||--o{ AccommodationInvites : "From и To"
```

Заявка на поселение — **групповая**: одна `AccommodationRequest` объединяет несколько
`Claims` (связь идёт от заявки: `Claims.AccommodationRequest_Id`). `AccommodationInvites` —
приглашения «поселись со мной», между заявками.

Комнаты принадлежат **категории**, а не типу поселения ([ADR020](adr020-room-category-split.md)):
из одной категории могут селиться несколько типов с разной ценой и вместимостью. Группа покупает
тип, а живёт в комнате категории этого типа. Удаление категории каскадом удаляет её комнаты.

---

## 8. Пользователи

```mermaid
erDiagram
    Users {
        int UserId PK
        string UserName
        string Email
        string PasswordHash
        string BornName "имя"
        string FatherName "отчество"
        string SurName "фамилия"
        string PrefferedName "как обращаться"
        bool VerifiedProfileFlag
        bool IsBastiliaMember "член клуба «Бастилия», из рейтинга"
        int SelectedAvatarId FK
    }

    UserAuthDetails {
        int UserId PK "он же FK, 1:1"
        bool EmailConfirmed
        bool IsAdmin
        datetime RegisterDate
        datetimeoffset LastLoginDate
        string AspNetSecurityStamp
    }

    UserExtras {
        int UserId PK "он же FK, 1:1"
        byte GenderByte "enum Gender"
        byte Gender "legacy: колонка есть в базе с 2015 года, модель её не отображает"
        string PhoneNumber
        string Telegram
        string Vk
        bool VkVerified
        string Livejournal
        string Nicknames
        string GroupNames
        datetime BirthDate
        enum SocialNetworksAccess "ContactsAccessType"
        bool EnableTelegramPlayerDigestNotification
        string PassportData "видно мастерам только при PlayerAllowedSenstiveData"
        string RegistrationAddress "то же"
    }

    AllrpgUserDetails {
        int UserId PK "он же FK, 1:1"
        int Sid "id в allrpg.info"
        string JsonProfile
        bool PreventAllrpgPassword "obsolete"
    }

    UserExternalLogins {
        int UserExternalLoginId PK
        int UserId FK
        string Provider "telegram, Vkontakte и др., max 450"
        string Key
    }

    UserAvatars {
        int UserAvatarId PK
        int UserId FK
        enum AvatarSource
        string ProviderId "Google, VKontakte и др."
        string OriginalUri
        string CachedUri "копия в нашем хранилище"
        bool IsActive
    }

    UserSubscriptions {
        int UserSubscriptionId PK
        int UserId FK
        int ProjectId FK
        int CharacterGroupId FK "ровно один из трёх"
        int CharacterId FK "ровно один из трёх"
        int ClaimId FK "ровно один из трёх"
        bool ClaimStatusChange
        bool Comments
        bool FieldChange
        bool MoneyOperation
        bool AccommodationChange
    }

    SiteBanners {
        int SiteBannerId PK
        string Text "nvarchar(1000), markdown"
        bool MastersOnly "только для мастеров"
        datetime CreatedAt "UTC"
        int CreatedById FK "админ, опубликовавший баннер"
        datetime WithdrawnAt "null = не снят, UTC"
    }

    Users ||--|| UserAuthDetails : ""
    Users ||--|| UserExtras : ""
    Users ||--|| AllrpgUserDetails : ""
    Users ||--o{ UserExternalLogins : "уникально по UserId и Provider"
    Users ||--o{ UserAvatars : ""
    Users |o--o| UserAvatars : "SelectedAvatar"
    Users ||--o{ UserSubscriptions : ""
    CharacterGroups |o--o{ UserSubscriptions : ""
    Characters |o--o{ UserSubscriptions : ""
    Claims |o--o{ UserSubscriptions : ""
```

`UserSubscriptions` — подписка на события; ровно одна из трёх ссылок
(`CharacterGroupId`, `CharacterId`, `ClaimId`) должна быть заполнена, это проверяется
в `IValidatableObject`, а не в БД.

`SiteBanners` — объявления администрации на страницах сайта ([ADR034](adr034-site-banners.md)).
У каждой аудитории (`MastersOnly`) показывается своя строка с максимальным `SiteBannerId`, если она
не снята. Кто закрыл баннер, в БД не хранится — это cookie браузера.

Два виртуальных пользователя зарезервированы по email: `payments@joinrpg.ru`
(онлайн-платежи) и `robot@joinrpg.ru` (фоновые джобы).

---

## Отдельные БД (PostgreSQL)

Это **не** часть основной БД: отдельные подключения, EF Core, свои миграции.
FK на `Users`/`Projects` тут нет физически — только id и индексы.

```mermaid
erDiagram
    NotificationMessages {
        int NotificationMessageId PK
        string Header "max 1024"
        string Body
        int InitiatorUserId "индекс, FK нет — другая БД"
        int RecipientUserId "индекс, FK нет — другая БД"
        string EntityReference "ссылка на проект, заявку и т.п.; индекс text_pattern_ops — выборка по префиксу"
        bool SkipSignature
        datetimeoffset CreatedAt
    }

    NotificationMessageChannels {
        int NotificationMessageChannelId PK
        int NotificationMessageId FK
        enum Channel "NotificationChannel: Email, Telegram и др."
        string ChannelSpecificValue "адрес в канале, max 1024"
        enum NotificationMessageStatus
        datetimeoffset SendAfter "не раньше этого момента следующая попытка"
        int Attempts
    }

    NotificationMessages ||--o{ NotificationMessageChannels : "по одному на канал"
```

```mermaid
erDiagram
    DailyJobRuns {
        int DailyJobRunId PK
        string JobName UK "уникально вместе с DayOfRun"
        date DayOfRun UK
        enum JobStatus "DailyJobStatus: Started, Succeed, Failed"
        string MachineName "имя пода, где запущена джоба"
    }
```

Очередь уведомлений (`JoinRpg.Dal.Notifications`) — [ADR003](adr003-notifications.md);
выборка следующего сообщения идёт сырым SQL с `LIMIT 1 FOR UPDATE SKIP LOCKED`.
Трекинг джоб (`JoinRpg.Dal.JobService`) — [ADR002](adr002-dailyjobs.md); уникальный индекс
`(JobName, DayOfRun)` и есть механизм «не чаще раза в сутки».

---

## Если диаграммы всё равно перегружены

Два сокращения уже применены, они описаны выше в «Как читать»: на доменных диаграммах
не рисуются связи с `Projects` (их заменяет договорённость про колонку `ProjectId`)
и оставлены только смысловые связи с `Users`. Это убрало 23 линии из 8 диаграмм.

Что можно убрать дальше, по убыванию выигрыша:

1. **Аудиторские поля** — `CreatedAt` / `CreatedById` / `UpdatedAt` / `UpdatedById`
   есть у `Characters`, `CharacterGroups`, `GameReport2DTemplate`. Их можно свернуть
   в одну фразу «у этих таблиц есть стандартный аудит» и не показывать колонками.
2. **Флаги** — `ProjectAcls` это 11 булевых прав, `ProjectDetails` — два десятка
   переключателей. Их можно свернуть в одну строку `bool Can* "11 флагов прав"`.
3. **Таблицы связей m2m** — `PlotElementCharacters`, `KogdaIgraGameProjects` и прочие
   можно нарисовать как прямое `}o--o{` без промежуточной сущности.
4. **Служебные домены** — `AdvertisementLogEntries`, `GameReport2DTemplate`,
   `AllrpgUserDetails`, `ProjectItemTags` можно вообще не показывать: они почти
   не связаны с остальной схемой.

Учтите, что 1, 3 и 4 убирают из документа таблицы или колонки, а их состав сверяется
тестом `DbSchemaDocumentationScenario` — его придётся учить исключениям.
Минимальная полезная версия — обзорная карта плюс домены 2, 3 и 6
(поля, персонажи-заявки, финансы): в них живёт почти вся неочевидная логика.
