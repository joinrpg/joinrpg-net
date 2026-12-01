# Унификация кнопки «Войти через ВКонтакте» в Portal и IdPortal

Дата: 2026-12-01
Статус: на согласовании

## Intent

Кнопка входа через ВКонтакте на основном сайте (Portal, MVC + cshtml) и на портале
аккаунтов (IdPortal, Blazor) должна быть полностью одинаковой: одинаково выглядеть и
запускать один и тот же флоу. Сегодня это два независимых решения, разошедшихся и
визуально, и семантически.

Текущее состояние (что различается):

- **Внешний вид.** Portal: `_ExternalLoginsListPartial.cshtml` — bootstrap-кнопка с
  подписью-провайдером «Vkontakte» (латиница), VK выделен `btn-primary`, заголовок
  `<h4>Cоциальные сети</h4>`. IdPortal: `ExternalLoginPicker.razor` —
  `JoinButton Preset="ButtonPreset.Vkontakte"` («ВКонтакте», при клике «Входим...»,
  стиль `join-btn--info`), заголовок `<h2>Cоциальные сети</h2>`.
- **Провайдеры.** Portal перечисляет настроенные схемы
  (`GetExternalAuthenticationSchemesAsync`) и показывает «логин через социальные сети
  выключен», если их нет. IdPortal захардкодил `provider="Vkontakte"` и показывает
  кнопку всегда, даже если VK не настроен.
- **Место показа.** Portal — только страница логина. IdPortal — логин и регистрация
  (кнопку на регистрации сознательно оставляем, см. решения).
- **Поведение после колбэка из ВК.** Portal (`AccountController.ExternalLoginCallback`)
  умеет полный флоу: вход по привязке, автоподтверждение email и автопривязка VK при
  совпадении email, страница конфликта аккаунтов (`AccountConflict`), регистрация
  нового аккаунта через VK (`ExternalLoginConfirmation` с галочкой правил), извлечение
  профиля (`ExternalLoginProfileExtractor`, дата рождения). IdPortal
  (`ExternalLogin.razor`) умеет только вход для уже привязанных; все остальные случаи
  молча редиректятся на `https://MainHost/Account/Login` без returnUrl и объяснений.
  `ExternalLoginProfileExtractor` не вызывается.
- **Endpoint.** Portal постит форму в MVC `AccountController.ExternalLogin`; IdPortal —
  в minimal API `/Account/PerformExternalLogin`.

## Goals

- Одна и та же разметка кнопки (и секции) в обоих приложениях — общий компонент,
  а не копия верстки.
- Один и тот же код обработки флоу после возврата из ВК в обоих приложениях —
  общий сервис, а не портированная копия.
- Паритет поведения: вход по привязке, автопривязка по email, регистрация нового
  пользователя через VK (включая со страницы регистрации IdPortal), страница
  конфликта, извлечение профиля.
- Динамический список провайдеров (паритет с Portal): если VK не настроен, кнопки нет,
  показывается сообщение «К сожалению, логин через социальные сети выключен.».

## Non-goals

- Новые провайдеры (остается VK-only; компонент просто не ломается, если схемы
  появятся).
- Изменение флоу привязки/отвязки VK в профиле (Manage в Portal, Manage/ExternalLogins
  в IdPortal) — отдельная тема.
- Перенос входа через VK с Portal на IdPortal или наоборот — оба приложения остаются
  точками входа со своими cookie.

## Anti-goals

- Дублирование логики флоу между MVC-контроллером и Blazor-страницей.
- Ручная cshtml-верстка «под пресет», которая разойдется с `ButtonPreset.Vkontakte`
  при его изменении.

## Constraints

- Portal — MVC cshtml со Blazor-островами (`Html.RenderComponentAsync`,
  `RenderMode.Static`/`WebAssemblyPrerendered`); IdPortal — Blazor SSR + WASM.
- Общий код флоу и общий UI живут в `Joinrpg.Web.Identity` (там уже
  `AddJoinExternalLogins`, `ExternalLoginProfileExtractor`, `JoinUserManager`). Проект
  не пакуется (`IsPackable=false` по умолчанию) — никакой NuGet-церемонии
  (PublicAPI/CHANGELOG) не требуется.
- **Код, разделяемый между Portal и IdPortal, — временный.** Долгосрочно IdPortal
  выучится всему, что касается аккаунта, и всё из `Joinrpg.Web.Identity` целиком
  мигрирует туда. Поэтому: никакого нового проекта «на вырост» — общий auth-мешок
  собирается в одном месте, откуда его потом проще перенести одним куском.
- UI-строки на русском; видимые строки — только в слое UI.
- Новый проект под общий код **не заводится** (см. Constraints: общий код временный).

## Approaches (выбранные решения)

1. **Поведение — паритет через общий сервис** (выбрано). Логика
   `AccountController.ExternalLoginCallback` переносится в сервис
   `ExternalLoginFlowService` в `Joinrpg.Web.Identity`; контроллер Portal и страница
   `ExternalLogin.razor` IdPortal становятся тонкими и маппят результат на
   View/Redirect. Альтернативы, отвергнутые: «осознанно только вход для привязанных на
   IdPortal» (нет паритета — против цели), «портировать копию флоу в Blazor» (двойная
   поддержка, расхождение гарантировано).
2. **Вид кнопки — пресет IdPortal** (выбрано). Эталон —
   `JoinButton Preset="ButtonPreset.Vkontakte"`: «ВКонтакте», `join-btn--info`,
   состояние «Входим...». Альтернатива «как в Portal» (bootstrap `btn-primary`, подпись
   «Vkontakte») отвергнута: латиница нарушает правило русских UI-строк, нет
   дизайн-системы.
3. **Portal получает кнопку через Blazor-остров** (выбрано). Общий компонент
   рендерится на cshtml-странице логины через `RenderComponentAsync(...,
   RenderMode.Static)`. Альтернатива «ручная cshtml-верстка под пресет» отвергнута:
   гарантированное расхождение при изменении пресета.
4. **Кнопка на Register IdPortal остается** (выбрано) — следовательно, флоу регистрации
   через VK должен работать и там (покрывается решением 1 + Blazor-страницы
   подтверждения, см. ниже).

## Design

### 1. Общий компонент `ExternalLoginPicker` в Joinrpg.Web.Identity

Переносится из IdPortal (`Components/Account/Shared/ExternalLoginPicker.razor`) в
`Joinrpg.Web.Identity`, откуда используется обоими приложениями. Для этого проекту
нужны два изменения:

- SDK `Microsoft.NET.Sdk` → `Microsoft.NET.Sdk.Razor` (компонентный проект);
- `ProjectReference` на `JoinRpg.Common.WebComponents` (нужен `JoinButton` с пресетом).
  Цикла зависимостей нет (WebComponents зависит только от PrimitiveTypes). Плата:
  `JoinRpg.IdPortal.OAuthServer`, ссылающийся на Identity, транзитивно получит
  WebComponents — неиспользуемая зависимость, приемлемая для временного решения.
  *(Мой вызов: слоение вывернуто наизнанку — Identity знает о UI-пакете. Это
  осознанный компромисс ровно на время жизни общего кода, см. Constraints.)*

Свойства компонента:

- Параметры: `ReturnUrl` (string?) — страницы-хосты передают его явно; `Providers` — список
  доступных провайдеров (DTO `ExternalLoginScheme(Name, DisplayName)` из того же проекта).
  **Компонент не дёргает `SignInManager` сам**: он остается «глупым» (только разметка
  формы и кнопки), а владение данными — у хостов. Это сохраняет компонент переносимым
  при будущей миграции в IdPortal и не втягивает Identity-зависимости в рендер. Хосты
  получают схемы через
  `SignInManager.GetExternalAuthenticationSchemesAsync()` и передают параметром
  (Portal — из `CreateLoginPageViewModelAsync`, IdPortal — на страницах). Хардкод
  `Vkontakte` при этом уходит: имя схемы сравнивается с константой.
- Если схем нет — текст «К сожалению, логин через социальные сети выключен.»
  (паритет с Portal).
- Заголовок секции «Социальные сети» компонент рисует **сам**, фиксированным
  уровнем `<h4>` — паритет вида между сайтами. *(Мой вызов: h4, как сейчас в Portal —
  секции в колонках-боковинах. Следствие: соседний заголовок секции на странице логина
  IdPortal «Войти по email и паролю» приводится с h2 на h4; в IdPortal Register.razor
  шаблонный `<h3>Use another service to register.</h3>` убирается как дубль заголовка
  компонента.)*
- Рендер — статический: форма постит обычный HTML-form, интерактивность не нужна.
  Состояние «Входим...» в статике недостижимо — приемлемо, сабмит и так уводит со
  страницы. *(Мой вызов против `WebAssemblyPrerendered`: форма логина не должна
  зависеть от загрузки WASM.)*
- Форма постит **от корня** на `/Account/PerformExternalLogin` (root-relative: относительный
  путь со страницы `/Account/Login` резолвится браузером в `/Account/Account/...` — так
  кнопка на IdPortal сейчас постит в никуда) с `<AntiforgeryToken />`
  и hidden `ReturnUrl` (по одной кнопке на провайдера — как сейчас в Portal,
  `name="provider"`).

Использование:
- Portal: `_ExternalLoginsListPartial.cshtml` заменяется на
  `@(await Html.RenderComponentAsync<ExternalLoginPicker>(RenderMode.Static, new { ReturnUrl = Model.ReturnUrl }))`;
  контроллер больше не собирает `ExternalLoginListViewModel`.
- IdPortal: `Login.razor` и `Register.razor` используют тот же компонент
  (`<ExternalLoginPicker ReturnUrl="ReturnUrl" />`).

### 2. Общий endpoint `Account/PerformExternalLogin`

В `Joinrpg.Web.Identity` — общий маппер
`MapJoinExternalLoginEndpoints(IEndpointRouteBuilder, string externalLoginCallbackPath)`
(аналог существующего `IdentityComponentsEndpointRouteBuilderExtensions` в IdPortal):

- `POST /Account/PerformExternalLogin` — принимает `provider`, `returnUrl`,
  вызывает `signInManager.ConfigureExternalAuthenticationProperties` и `Challenge`.
  Redirect target = `externalLoginCallbackPath` + `ReturnUrl`/`Action=LoginCallback`
  query — **путь колбэка параметризован, т.к. у приложений разные колбэки**: Portal —
  `/Account/ExternalLoginCallback` (существующий MVC-экшен `AccountController`), IdPortal —
  `/Account/ExternalLogin` со `Action=LoginCallback` (`ExternalLogin.razor`). Настройки
  VK-приложения (redirect URI) при этом **не меняются**.
- Endpoint помечается antiforgery-валидацией; оба приложения должны вызывать
  `UseAntiforgery` (у IdPortal есть; в Portal проверить и добавить при отсутствии).
- IdPortal: локальный `MapPost("/PerformExternalLogin", ...)` удаляется, вместо него
  общий маппер.
- Portal: добавляется маппинг общего endpoint'а; старый MVC `AccountController.
  ExternalLogin` (POST) удаляется после переезда partial'а.

### 3. Общий сервис флоу `ExternalLoginFlowService`

В `Joinrpg.Web.Identity`. Метод `HandleExternalLoginCallbackAsync(HttpContext, string?
returnUrl, CancellationToken)` возвращает размеченный union-результат:

- `SignedIn(UserIdentification userId)` — вход выполнен, профиль извлечен.
- `LockedOut` — редирект на страницу блокировки.
- `Conflict(AccountConflictData)` — внешний логин привязан к другому аккаунту.
- `ConfirmationRequired(ExternalLoginConfirmationData)` — пользователь не найден,
  нужна регистрация через VK.
- `Failure` — внешняя кука/инфо не получены, редирект на логин.

Сервис перенимает логику `AccountController.ExternalLoginCallback` построчно:
`GetExternalLoginInfoAsync` → `ExternalLoginSignInAsync` → матчинг по email
(автоподтверждение email, автопривязка `AddLoginAsync`, AccountConflict) →
`ExternalLoginProfileExtractor.TryExtractProfile`.

Сервис **провайдер-агностичен**: он работает с `ExternalLoginInfo`
(LoginProvider/ProviderKey/email-claims) и ничего не знает про ВК — при переносе
VK-центричные тексты логов обобщаются на `loginInfo.LoginProvider`. Провайдер-специфика
сидит только в `ExternalLoginProfileExtractor` (фото, bdate, vk-id) и в конфигурации
(`AddJoinExternalLogins`): добавление нового OAuth-провайдера не потребует изменений
в сервисе, endpoint'е и picker'е (picker для не-VK схем рисует кнопку по `DisplayName`).

- Portal: `AccountController.ExternalLoginCallback` становится тонким — вызов сервиса
  и маппинг результата на существующие View (`Lockout`, `AccountConflict`,
  `ExternalLoginConfirmation`) или `RedirectToLocal`. ViewModel'и
  (`AccountConflictViewModel`, `ExternalLoginConfirmationViewModel`) остаются в
  Portal-складке веб-моделей.
- IdPortal: `ExternalLogin.razor` вызывает сервис; результат маппится на состояния
  самой страницы `/Account/ExternalLogin` — как у Portal колбэк-экшен рендерит
  разные View на одном URL:
  - `ConfirmationRequired` → состояние с формой и галочкой правил (текст правил
    вынесен в общий компонент `RegistrationRules` в `Joinrpg.Web.Identity`,
    Portal-частичное `_RegistrationRules.cshtml` его переиспользует через остров).
  - `AccountConflict` → состояние с текстом конфликта (аналог `AccountConflict.cshtml`).
  Отдельные роуты не вводятся: POST подтверждения обрабатывается формой этой же
  страницы через вызов `ConfirmExternalLoginAsync` (механизм — обработка в странице,
  не отдельный endpoint).

### 4. Порядок работ (предложение для плана)

1. `ExternalLoginFlowService` + тонкий `AccountController` Portal (без смены UI —
   поведение не меняется, покрыть существующими/новыми юнит-тестами).
2. Общий `ExternalLoginPicker` + `MapJoinExternalLoginEndpoints` + остров в Portal;
   удаление `_ExternalLoginsListPartial.cshtml` и MVC ExternalLogin.
3. IdPortal: общий picker, `ExternalLogin.razor` через сервис, страницы
   `ExternalLoginConfirmation` / `AccountConflict`, регистрация через VK работает.
4. Register IdPortal: кнопка остается, проверить end-to-end сценарий
   «регистрация через VK с IdPortal».

### 5. Что оставлено билдеру плана

- Имена типов/методов, точные сигнатуры результата, состав viewmodel/data-DTO.
- Механизм POST подтверждения регистрации через VK (endpoint vs обработка в странице).
- Корректная antiforgery-валидация на новом endpoint'е (в обоих приложениях
  `UseAntiforgery` уже вызывается — Portal: `Startup.cs`, IdPortal: `Program.cs`).
- Разрезка на PR по шву совместимости (см. порядок выше).

## Деплой-чеклист (вне репозитория)

- У VK-приложения прописаны оба redirect URI:
  `https://<main-host>/Account/ExternalLoginCallback` и
  `https://<id-host>/Account/ExternalLogin?Action=LoginCallback`. Изменение **не
  добавляет** новых redirect URI (колбэк-пути параметризованы, см. §2) — достаточно
  подтвердить, что оба существующих URI зарегистрированы у владельца приложения ВК.
