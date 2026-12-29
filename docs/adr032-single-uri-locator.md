# ADR032. Единая реализация URI-локаторов, проверенная роутингом

## Статус

Реализовано (PR 1–7: #6455, #6457, #6465, #6466, #6467, #6469, #6477). Предложено 2026-12-11,
реализовано стеком PR, см. «План».

## Контекст

Ссылки на страницы портала строят локаторы: `IUriLocator<T>` из `JoinRpg.Common.PrimitiveTypes` и
именованные `I*UriLocator` из `JoinRpg.Web.*`. Реализаций две:

- **серверная** `UriServiceImpl` (`JoinRpg.Portal/Infrastructure`) — 40 интерфейсов-локаторов плюс
  `IUriService` и `INotificationEntityLinkRenderer`. Ссылки собирает `LinkGenerator`, результат
  всегда абсолютный (хост запроса, вне запроса — `NotificationsOptions.BaseDomain`);
- **клиентская** `UriLocatorExtensions.UriLocator` (`JoinRpg.Blazor.Client`) — 18 интерфейсов,
  нужных островам в WASM (в DI зарегистрировано 17: `IUriLocator<CharacterIdentification>` забыт),
  пути записаны строками и относительны.

Расхождение ловит `UriLocatorConsistencyTests`, и у такой схемы три недостатка:

1. **Каждую ссылку для острова пишут дважды** и ещё раз — случаем в тесте. Случаи ведутся вручную,
   и метод без случая не проверяется вовсе: шесть `IUriLocator<T>` клиентской реализации
   (`CharacterIdentification`, `CharacterLinkSlimViewModel`, `UserLinkViewModel`,
   `ProjectIdentification`, `ClaimIdentification`, `ProjectRolesListIdentification`) тест не сверяет.
2. **Тест сверяет две реализации между собой, но не с контроллером.** Что путь клиентской стороны
   ведёт в живой action, гарантирует только серверная, а `LinkGenerator` тоже может собрать
   правдоподобную, но неверную ссылку: route value с неверным именем молча уходит в query.
   Для расписания и поселения путь пришлось закреплять в тесте литералом.
3. **Пререндер и WASM отдают разные ссылки**: на сервере остров получает абсолютные, в браузере —
   относительные. На этой разнице остров уже падал: у относительного URI `AbsoluteUri` бросает
   исключение (`ProjectClaimButtonsRelativeUriTest`).

## Решение

### Одна строковая реализация

`UriLocator` — один класс в новом проекте `JoinRpg.Web.UriLocators` (`src/Web`), разложенный
partial-файлами по областям (`UriLocator.Accommodation.cs`, `UriLocator.Finances.cs`…).
Проект ссылается на `Web.*`, где объявлены интерфейсы (ProjectCommon, Schedule, Plots, Accommodation,
ProjectMasterTools, Finances, Comments, Claims), — это первый `Web.*`, который зависит почти от всех остальных;
сам он ни от чего серверного не зависит и собирается для browser.

`AddUriLocator()` регистрирует его **по всем интерфейсам-локаторам, которые реализует класс**
(рефлексией), — отдельного списка, который можно забыть дополнить, нет. Её вызывают и
`Blazor.Client`, и `Portal`.

Пути пишутся строками, в единой форме:

- **литеральные сегменты пути — в нижнем регистре**, как их отдаёт `LinkGenerator` при
  `LowercaseUrls = true`;
- **ключи query — ровно как имена параметров action'а или свойств страницы, которые их связывают**,
  свойства — в camelCase (`characterGroupId`, `hotOnly`, `plotFolderId`, `claimIds`). Если параметр
  назван иначе, ключ повторяет его как есть: `CharacterController.Create` связывает `charactergroupid`;
- bool в query — `true`/`false`;
- всё, что не целое число (токены, `CompressedIntList`, строковые id), экранируется
  `Uri.EscapeDataString`;
- фрагменты (`#comment{id}`, якоря панелей) регистрозависимы и пишутся как есть;
- форма ссылок на персонажа, заявку и группу остаётся той, что разбирает `MasterExportLinks` (DRP).

### Абсолютные ссылки везде

`IBaseUriProvider` (в том же проекте) даёт базовый адрес:

- в `Portal` — хост текущего запроса, вне запроса — `NotificationsOptions.BaseDomain` (нынешний
  `UriServiceImpl.GetBaseDomain`). Читается **на каждый вызов** через `IHttpContextAccessor` и не
  кешируется: иначе ссылки зафиксировались бы по первому запросу или по `BaseDomain`, если первым
  был фоновый job;
- в WASM — `NavigationManager.BaseUri` (там он singleton).

Локатор всегда отдаёт абсолютный URI. Потребители, которым он нужен (письма, Telegram, адреса
возврата в банк из `PaymentsService`, админка ПСКБ, Excel-выгрузки через `ClosedXmlExcelBackend`,
`MassProjectEmailService`), не меняются, а пререндер и WASM дают одинаковые ссылки.

### Ссылки проверяет настоящий роутинг

`UriLocatorRouteTests` (`JoinRpg.Portal.Test/UriRouting`) поднимает портал с тестовой
`RouteProbeMatcherPolicy`. Та стоит последней в цепочке политик сопоставления и на запросе с
заголовком `X-Route-Probe` подменяет выбранный роутингом endpoint пробой, которая возвращает его
описание. Action не выполняется, база не нужна. Для каждого случая тест проверяет:

- URL однозначно ведёт в ожидаемый action (`nameof`) или Razor-страницу, с учётом HTTP-метода;
- каждый ключ query этот endpoint умеет связать;
- значения из пути и query после декодирования совпадают с ожидаемыми;
- фрагмент совпадает с ожидаемым (пустой, если не задан) — роутинг его не видит, а якорь ломается
  молча.

Случай задаётся выражением над интерфейсом; случаи разложены partial-файлами по тем же областям,
что и реализация. Отдельный тест рефлексией собирает все методы всех интерфейсов, которые реализует
`UriLocator`, и падает, если у метода нет случая. Ещё один — что каждый такой интерфейс резолвится из
`AddUriLocator()`, а в контейнере портала — именно в `UriLocator`, а не в `UriServiceImpl`.
`IBaseUriProvider` роутинг не проверяет — у обеих его реализаций свои юнит-тесты.

### Серверный API поверх общего локатора

`IUriService.GetUri(ILinkable)` и `INotificationEntityLinkRenderer` остаются в `Portal` тонким
адаптером над `UriLocator`. Покрытие «по методам интерфейсов» ветки `switch` по `LinkType` не видит,
поэтому для адаптера — случай на каждый `LinkType`. Для `CommentDiscussion` и платёжных
`PaymentSuccess`/`PaymentFail`/`PaymentUpdate` методов-локаторов не было — их добавил PR 7:
`ICommentUriLocator.GetDiscussionUri` и `IClaimPaymentUriLocator` в `JoinRpg.Web.Finances`, а для
`ResultUser` — `IUriLocator<UserIdentification>`. Адреса возврата из банка (`Payment*`) тест
адаптера, кроме роутинга, сверяет с прежним текстом побайтно.
`LinkGenerator` и `IHttpContextAccessor` уходят из построения ссылок; последний остаётся только в
серверном `IBaseUriProvider`.

Позже (ADR036) `GetCommentUri` и `GetDiscussionUri` из `ICommentUriLocator` заменены на
`IUriLocator<ProjectCommentIdentification>` и `IUriLocator<ProjectDiscussionIdentification>`, а для id, тип которого
заранее не известен, добавлен `IUriLocator<IProjectEntityId>`.

### `ICommentUriLocator` и в WASM

Remarks `ICommentUriLocator` говорили, что раз обсуждение рендерится статически (ADR026 §3),
реализация нужна только серверная. Сам ADR026 этого не решает, так что пересматривать в нём нечего;
после PR 6 реализация одна и в WASM доступна, хотя острова обсуждения нет — `JoinRpg.Web.Comments`
и так уже попадает в WASM транзитивно через `Web.Claims`.

## Чего не делаем

- **Не генерируем ссылки из роутов** (source generator, таблица маршрутов в WASM): дороже, а тест
  маршрутов даёт ту же гарантию.
- **Не трогаем `Url.Action`/`asp-action` в `.cshtml`**: это не локаторы, и `LinkGenerator` там на месте.
- **Не меняем роуты контроллеров и страниц.** Если тест маршрутов найдёт неверную ссылку — чиним
  ссылку, а роут остаётся.
- **Не трогаем фейки локаторов в bUnit-тестах `Web.*`**: они проверяют компоненты, а не ссылки.
- IdPortal и WebComponentBook не затронуты — у них своих реализаций локаторов нет
  (`DemoUserLinkLocator` — демо-фейк).

## Последствия

- Новую ссылку пишут один раз, вместе со случаем теста; без случая тест покрытия красный.
- Гарантия «ссылка ведёт в живой action» смещается с рантайма `LinkGenerator` на тест маршрутов,
  поэтому полнота покрытия обязательна.
- Экранирование — вручную; ошибки в нём ловит сверка значений, если у случая есть подходящие данные
  (запятая в `CompressedIntList`, строковый токен).
- Ключи query, которые связывают кастомные model binder'ы или `[FromQuery(Name = …)]` на свойствах
  вложенных моделей, тест распознаёт приблизительно — такие случаи помечаются в тесте явно.
- **Меняется форма некоторых серверных ссылок** — текст, но не адресат. Например, в PR 2 ключи
  query переходят на имена параметров (`?PlotFolderId=17` → `?plotFolderId=17`, `PrintMode=True` →
  `printMode=true`), а запятая в `CompressedIntList` и скобки в id вводной экранируются
  (`claimIds=75%2C75`). Привязка моделей к регистру ключей и к экранированию нечувствительна, так что
  старые закладки работают. Каждое такое изменение перечисляется в описании своего PR.
- `UriLocatorConsistencyTests` больше не нужен; правило «у локатора острова нет клиентской
  реализации — допиши» теряет смысл: реализация одна.

## План

Стек PR; PR 3–6 после PR 2 логически независимы. Реализация, случаи теста и регистрация разложены
по областям, так что общим у них остаётся только список интерфейсов `UriServiceImpl` — конфликты там
решаются ребейзом.

1. **Тест маршрутов** для всех 18 интерфейсов клиентской реализации, против обеих реализаций.
   `AddUriLocator()` в `Blazor.Client` переходит на регистрацию рефлексией (заодно регистрируется
   забытый `IUriLocator<CharacterIdentification>`). Расхождения, если найдутся, — отдельными
   коммитами с описанием.
2. **Общий проект и `IBaseUriProvider`.** Клиентская реализация переезжает в
   `JoinRpg.Web.UriLocators` и становится абсолютной, `Portal` вызывает `AddUriLocator()` и убирает
   эти 18 интерфейсов из `UriServiceImpl`; там, где `UriServiceImpl` пользуется ими внутри себя
   (`GetUri(ClaimIdentification)`, `GetUri(ProjectIdentification)`, касты к `IProjectUriLocator` и
   `IBadgeTemplateUriLocator`), он получает зависимость на эти интерфейсы (их отдаёт `UriLocator`). Заодно
   `UriServiceImpl` берёт базовый адрес из `IBaseUriProvider`, а не считает его сам. Тест, что контейнер портала
   отдаёт `UriLocator`, юнит-тесты `IBaseUriProvider`. Удаляется `UriLocatorConsistencyTests`.
   Обновляются `docs/structure.md`, XML-доки про «две реализации» (`IScheduleUriLocator`,
   `IAccommodationUriLocator`), статус ADR — «Принято».
3. **Поселение**: `IUriLocator<>` для `AccommodationType`, `AccommodationRequest`,
   `AccommodationRoom`, `RoomCategory`, `AccommodationInvite`, `AccommodationGroup`.
4. **Финансы**: `FinanceOperation`, `MoneyTransfer`, `PaymentType`, `Expense`, `ExpenseCategory`.
5. **Сюжеты, поля, мастера**: `PlotElement`, `PlotVersion`, `ProjectField`, `ProjectFieldVariant`,
   `ProjectBadgeTemplate`, `ProjectMaster`, `MyClaimInProject`.
6. **Обсуждения**: `ClaimComment`, `ForumComment`, `ForumThread`, `ICommentUriLocator`; remarks
   `ICommentUriLocator`.
7. **Серверный API**: локаторы для `CommentDiscussion` и `Payment*`, `IUriService` и
   `INotificationEntityLinkRenderer` через `UriLocator` со случаем на каждый `LinkType`,
   `LinkGenerator` уходит из `UriServiceImpl`. Статус ADR — «Реализовано».
