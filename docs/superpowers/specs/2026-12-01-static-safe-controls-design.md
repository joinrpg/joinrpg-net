# Дизайн: статик-безопасные контролы Common.WebComponents

Дата: 2026-12-01
Статус: одобрено
Issue: joinrpg/joinrpg-net#6341

> **Поправка (2026-12-04).** Исходная посылка «биндер ищет `Email` или `Input.Email`» неверна:
> `[SupplyParameterFromForm] Input` связывает только `Input.Email`. Реализация по этому дизайну
> рендерила голые имена, и вход/регистрация в IdPortal перестали работать. Исправлено: в режиме
> `Static` форма каскадирует `InputNameScope.ExpressionPath` — имя поля = полный путь выражения
> привязки, как у штатного `InputText`. Места ниже, где сказано про «снятие префиксов» и «сырые
> имена», исправлены.

## Почему

Страницы `/Account/*` IdPortal — статический Blazor SSR (без `@rendermode`), формы постятся
нативно/enhanced, биндинг через `[SupplyParameterFromForm]`. Хотят перевести их полностью на
Common.WebComponents, но формовые контролы считались несовместимыми со статикой.

Разбор показал, что несовместимость уже, чем сформулировано в issue:

- **`JoinEditForm`** — единственный настоящий блокер: всё содержимое за `JoinInteractiveGate`
  (`RendererInfo.IsInteractive`), на статической странице форма не рендерится вовсе. Гейт
  существует потому, что каскадируемый `InputNameScope` префиксует имена полей
  (`{FormName}.{Property}`), а префиксные имена ломают `[SupplyParameterFromForm]`-биндинг
  (биндер ищет `Input.Email` — путь от параметра, — но не `external-login-confirmation.RulesApproved`
  и не голое `Email`). Гейт и префиксы — пара: статик-режим снимает гейт и заменяет префикс
  формы путём выражения привязки.
- **`CheckboxInput`** — уже статик-безопасен для постинга: пара checkbox(`value="true"`) +
  hidden(`false`) — классическая MVC-схема, созданная именно для постинга без JS (комментарий
  в файле). `@onchange` в статическом SSR не рендерится — инертен, не вреден. Статически не
  работают только `ValueChanged`/`NotifyFieldChanged`, которые статик-форме не нужны.
- **`JoinTextInput`** — постит нативно через `name`. Реальные пробелы: захардкожен
  `type="text"` (нужны email/password/hidden) и jquery-атрибуты `data-val-*`, бесполезные
  в IdPortal, но безвредные.

Первый потребитель — форма подтверждения в `ExternalLogin.razor` — существует в открытом
PR #6340 (ветка `vk-login-unify`), затем `Login.razor`/`Register.razor`.

## Цели / non-goals / anti-goals

**Цели**

- `JoinEditForm` пригоден для статических SSR-форм: рендерится без интерактивности, имена
  полей биндятся через `[SupplyParameterFromForm]`.
- `JoinTextInput` покрывает `type=email/password/hidden`.
- Статик-безопасность доказана тестами и задокументирована (README WebComponents).
- Страницы аккаунтов получают возможность полного перехода на Common.WebComponents
  (конверсия — отдельными PR, см. «Последовательность»).

**Non-goals**

- Интерактивный режим для страниц аккаунтов (путь 2 из issue) — отклонён: страница логина
  должна оставаться лёгкой и дружелюбной к медленному интернету.
- Замена `ValidationSummary`/`ValidationMessage`/`StatusMessage` — статик-безопасны как есть,
  Join-аналоги не нужны.
- Конверсия статических страниц вне `/Account/*` IdPortal.
- Префиксация имён на страницах IdPortal не нужна и вредна: там автодополнение настоящее
  (менеджеры паролей, `autocomplete="username"`) — см. дизайн
  [2026-11-14-field-names-autofill](2026-11-14-field-names-autofill-design.md)
  («IdPortal не мигрирует»).

**Anti-goals**

- Не сломать поведение `JoinEditForm` в интерактивных островах Portal: гейт + префиксы
  остаются режимом по умолчанию.
- Не ослабить защиту от нативного постинга префиксной формы (она и дальше невозможна
  в режиме по умолчанию).

## Подходы

Рассмотрены три, выбран **A** (пользователь):

- **A. Режим `Static` на существующих контролах.** `JoinEditForm.Static` снимает гейт и
  заменяет префиксы путём привязки; `JoinTextInput` += `Type`; `CheckboxInput` — только тесты/документация. Один API;
  страница может позже стать интерактивной снятием флага (в интерактивном режиме имена в
  биндинге не участвуют — работает EditContext).
- **B. Отдельный `JoinStaticForm`.** Не трогает `JoinEditForm`, но дублирует всю
  параметрическую поверхность обёртки над EditForm; при переводе страницы в интерактив
  компонент пришлось бы менять. Отклонён.
- **C. Голый `EditForm` на статик-страницах.** Ноль нового API, но не закрывает issue и
  сохраняет разнобой. Отклонён.

## Ключевые решения

### `JoinEditForm.Static` (новый параметр, `bool`, default `false`)

`Static = true`:

- Содержимое рендерится без `JoinInteractiveGate` — форма доступна в статическом SSR.
- Каскадируется `InputNameScope.ExpressionPath`: имя поля — полный путь выражения привязки
  (`Input.Email`, `Input.RulesApproved`), как у `InputText`; только так поле свяжется
  через `[SupplyParameterFromForm]`. Явный `Name` должен содержать путь сам (`Input.ProviderName`).
- `method="post"` рендерится принудительно (атрибут после `@attributes`, перекрывает
  переданный caller'ом): статик-форма с GET — почти всегда ошибка. Задокументировать.
- `FormName` остаётся обязательным (требование статического SSR к EditForm).

`Static = false` (default) — поведение байт-в-байт текущее: гейт + префиксы.

XML-doc параметра: режим только для нативного/enhanced постинга с `[SupplyParameterFromForm]`;
в интерактивных островах Portal не использовать (там префиксы — защита от автодополнения,
см. дизайн 2026-11-14).

### `JoinTextInput.Type` (новый параметр, enum `TextInputType`, default `Text`)

Новый enum `TextInputType` (`Text`/`Email`/`Password`/`Hidden`) — по конвенции пакета без
суффикса (`MessageDialogType`, `JoinIconType`); рендерится в нижнем регистре как `type="..."`.
Список намеренно узкий: компонент — текстовое поле, а не универсальный input.

Для парольных полей при конверсии страниц использовать `Trim="false"` (дефолтный `Trim=true`
в интерактиве обрезал бы пароль; в статике безвреден, но фиксируем правильный паттерн).

Отдельный `JoinPasswordInput` не заводим — `Type` покрывает случай и повторяет идиому
`InputText type="password"`.

### `CheckboxInput` — без изменений кода

Уже постит нативно (checkbox + hidden). Дополняем XML-doc: явно «статик-безопасен, пригоден
для статических SSR-форм». Требование для постинга: `@bind-Value` (даёт `ValueExpression` →
имя поля) — де-факто уже так (`FieldIdentifier.Create` без expression падает), фиксируем
в доке.

### README WebComponents — раздел «Статический SSR»

Список статик-безопасных контролов: `JoinAlert`, `JoinButton`, `FormRow`/`FormRowFor`,
`JoinErrorMessage`, `CheckboxInput`, `JoinTextInput`, `JoinEditForm Static`.
Прямой ответ на вопрос issue «что можно использовать на статических страницах».
(`FormHorizontal` из списка issue исключён: компонент `Obsolete` и будет удалён —
рекомендовать его для новых страниц нельзя.)

### Конверсия страниц (приёмники, отдельные PR)

- `ExternalLogin.razor` (форма подтверждения): `EditForm` → `JoinEditForm Static`,
  `InputCheckbox` → `CheckboxInput`, скрытое поле провайдера → `JoinTextInput Type="TextInputType.Hidden"`.
  Ручную проверку `RulesApproved` заменить на `[BooleanRequired(ErrorMessage = "...")]`
  (атрибут уже есть в WebComponents; `DataAnnotationsValidator` отработает его на сервере
  при постинге) — сообщение на русском по правилам репо.
- `Login.razor`/`Register.razor`: `JoinTextInput Type="TextInputType.Email"/"TextInputType.Password" Trim="false"`,
  `id` и `autocomplete` — через `AdditionalAttributes` (label `for` продолжает работать).
  Layout (`form-floating`) не меняем.

## Тесты

- bUnit `JoinEditFormTest` (умеет `SetRendererInfo(isInteractive: false)`):
  - `Static` + неинтерактивный рендерер → `<form>` рендерится, заглушки нет;
  - имя поля ребёнка — путь привязки (`Input.Email`, не `Login.Email` и не `Email`);
  - `method="post"` присутствует;
  - `Static=false` — существующие тесты не меняются (гейт + префикс).
- bUnit `JoinTextInputTest`: `Type=Password/Email/Hidden` рендерится в нижнем регистре; default `Text` → `text`.
- bUnit `CheckboxInputTest`: статик-рендер (неинтерактивный рендерер) — та же пара
  checkbox+hidden.
- IdPortal.Test: существующие сценарии (`LoginScenario`, `ForgotPasswordScenario` и др.)
  — регрессионная сетка при конверсии страниц (PR-2/3). В PR-1 интеграционные тесты
  не добавляем и не гоняем локально (AGENTS.md).

## Пакетные обязанности (JoinRpg.Common.WebComponents — NuGet)

- Новые публичные параметры → `pwsh scripts/Update-PublicApi.ps1` (RS0016).
- Запись в «Не выпущено» `CHANGELOG.md` пакета.
- Раздел в `README.md` (выше).

## Последовательность

Скоуп текущей работы — только PR-1 (решение пользователя). PR-2/3 — отдельные задачи позже.

Открытый PR #6340 правит все три конвертируемые страницы (`ExternalLogin.razor`,
`Login.razor`, `Register.razor`), поэтому обе конверсии стартуют от master только после
его мержа (решение пользователя) — иначе гарантированные конфликты.

1. **PR-1 (master, независим от #6340):** `JoinEditForm.Static`, `JoinTextInput.Type`,
   doc `CheckboxInput`, тесты, PublicAPI, CHANGELOG, README.
2. **PR-2 (после мержа #6340):** конверсия `ExternalLogin.razor`.
3. **PR-3 (после мержа #6340):** конверсия `Login.razor`/`Register.razor`.

## Оставлено за реализатором

- Точное имя флага (`Static` — предложение; допустимы `StaticRender`, `NativePost`).
- Демо статик-режима в WebComponentBook (опционально).
- Формулировки XML-doc и тексты ошибок валидации (на русском).
