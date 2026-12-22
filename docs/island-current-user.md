# Текущий пользователь и права в Blazor-острове

Острову не нужна отдельная webapi-ручка вида `.../currentuser` или `.../canmanagemoney`: сервер кладёт
текущего пользователя и его права в проекте страницы прямо в HTML, и остров получает их через DI.

## Что есть

Оба сервиса — в `JoinRpg.Web.ProjectCommon.CurrentUser`.

- **`CurrentUserState`** — `User` (`UserInfoHeader`: id, имя, аватарка) или `null` для анонима.
  Заполняется из `ICurrentUserAccessor`, поэтому имперсонация и все способы входа (cookie, JWT, MCP)
  учитываются так же, как на сервере. В HTML уезжает только `UserInfoHeader` и флаг `IsAdmin`
  (администратор сайта), а не набор claims из cookie. `IsAdmin` прав мастера в проекте не даёт — для них
  `CurrentProjectAccessState`.
- **`CurrentProjectAccessState`** — права в проекте страницы: `HasMasterAccess(projectId, permission)`,
  как `ProjectInfo.HasMasterAccess` на сервере (с `Permission.None` — мастер ли пользователь). `Access`
  равен `null`, если прав нет: страница не из проекта, проект не найден, это страница ошибки (в том числе
  отказ в доступе к проекту) или загрузка метаданных не удалась. Права другого проекта неизвестны — `false`.

```razor
@inject CurrentUserState CurrentUser
@inject CurrentProjectAccessState ProjectAccess

@if (ProjectAccess.HasMasterAccess(ProjectId, Permission.CanManageMoney)) { ... }
...
MasterId = CurrentUser.User?.UserId
```

## Что сюда не класть

- **Права, зависящие от данных**: своя ли запись, в каком она статусе, можно ли её удалить. Их считает
  сервер и отдаёт флагами в DTO строки — иначе правила разъедутся между сервером и WASM.
- **Что-то, кроме прав и личности.** Данные страницы — параметрами острова или через webapi.

Состояние — снимок на момент загрузки страницы и только для отрисовки: настоящая проверка прав
остаётся на сервере при каждом действии.

## Как устроено

- Сервер (`Portal`): `AddCurrentUserStateServer()` регистрирует scoped-сервисы и
  `RegisterPersistentService<…>(RenderMode.InteractiveWebAssembly)`. Права заполняет
  `CurrentProjectAccessResultFilter` — только для HTML-страниц (`ViewResult`, `PageResult`) с проектом в
  `HttpContext.Items`, по закешированным на запрос метаданным проекта. Страницу ошибки пропускает: она
  не трогает БД (#6232).
- Клиент (`Blazor.Client`): `AddCurrentUserStateClient()`.
- Состояние переносит `PersistentComponentState`: `<persist-component-state persist-mode="…WebAssembly" />`
  в `_Layout.cshtml`.

## Подводные камни

- **`persist-mode` обязателен.** Без него тег пишет состояние, только если на странице есть
  пререндеренный компонент: остров с `RenderMode.WebAssembly` получит анонима и пустые права —
  без ошибки.
- **Тег есть только в `_Layout.cshtml`.** Остров на странице с другим макетом (`_FullScreenLayout`,
  `_RoleGridPrintLayout`) или с `Layout = null` тоже молча получит анонима и пустые права — такому макету
  нужен свой `<persist-component-state persist-mode="…WebAssembly" />`.
- **На клиенте — singleton.** Восстановление берёт сервисы из корневого контейнера; scoped падает с
  `DirectScopedResolvedFromRootException`, и ни один остров страницы не стартует (сервер при этом
  отдаёт 200, ошибка только в консоли браузера).
- **`AuthorizeView` и `JoinAdminAuthorizeView` в островах Portal не работают:** у Portal нет каскадного
  `AuthenticationState` (`AddCascadingAuthenticationState`), а в `Blazor.Client` ещё и
  `AuthenticationStateProvider` с `AddAuthorizationCore` — компонент упадёт с исключением.
  Вместо них — `CurrentUserState.User` и `CurrentUserState.IsAdmin`.
- **Тип состояния едет через JSON.** Меняя `UserInfoHeader` или `ProjectAccessDto`, держать зелёным
  `CurrentUserStateJsonTest`.

## Тесты островов

В bUnit зарегистрировать состояние с нужными значениями:

```csharp
Services.AddSingleton(new CurrentUserState { User = new(new(4), new("master", null), null), IsAdmin = true });
Services.AddSingleton(new CurrentProjectAccessState { Access = new(projectId, [Permission.None, Permission.CanManageMoney]) });
```
