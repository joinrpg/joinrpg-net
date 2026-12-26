# JoinRpg.Common.WebComponents

Blazor-компоненты joinrpg.ru: кнопки, поля ввода, диалоги, панели, таблицы, подсказки, иконки,
ссылки на пользователей. Все компоненты с примерами — в каталоге
[components.joinrpg.ru](https://components.joinrpg.ru).

```
dotnet add package JoinRpg.Common.WebComponents
```

Нужен net11.0, `JoinRpg.Common.PrimitiveTypes` придёт зависимостью. Сайт может жить не в корне
домена (`PathBase`): статику пакета компоненты грузят от базового адреса сайта
(`NavigationManager.BaseUri`), а не по `/_content/...`. На сервере базовый адрес берётся из
`PathBase` запроса, в браузере — из `<base href>`, поэтому `<base href>` должен указывать на корень
сайта с учётом `PathBase` (в `.cshtml` — `<base href="~/" />`).

## Подключение

1. Пространство имён: в Blazor — `@using JoinRpg.Common.WebComponents` в `_Imports.razor`; в
   Razor Pages — в `_ViewImports.cshtml`, а компонент рендерится через
   `<component type="typeof(JoinIcon)" render-mode="Static" ... />`.

2. Статический CSS пакета — в layout, одной ссылкой (scoped-бандл подключается отдельно,
   как обычно). В нём палитра (переменные `--join-*`), иконки и общий вид кнопок, панелей и полей
   ввода; без него компоненты теряют цвета, рамки и отступы:

   ```html
   <link rel="stylesheet" href="_content/JoinRpg.Common.WebComponents/css/join-components.css" />
   ```

   `css/roboto.css` — для `JoinPrintableBadge` или если сайту нужен этот шрифт. `JoinPrintableBadge`
   рассчитан на Roboto: бейдж печатается им и подгоняет размер текста под ширину бейджа по его
   метрикам. Без `css/roboto.css` браузер возьмёт Arial, и строки бейджа выйдут другого размера.
   `css/variations.css` и `css/join-icons.css` остаются отдельными файлами, если нужна только палитра;
   `join-icons.css` берёт цвета иконок из палитры и без `variations.css` не работает.

3. Скрипт — поведение, которое не зависит от рантайма Blazor: подсказки, меню, поиск в списках,
   панели, окна, закрытие баннера и т. п. Blazor загружает его сам при старте интерактивного
   рантайма; на странице из одних статических компонентов добавьте тег. Адрес — тот же, что у
   Blazor: с MapStaticAssets `~/` в `.cshtml` и `@Assets[...]` в `App.razor`, иначе на странице с
   островом модуль выполнится дважды.

   ```html
   <script src="~/_content/JoinRpg.Common.WebComponents/JoinRpg.Common.WebComponents.lib.module.js" type="module"></script>
   ```

4. `JoinAdminAuthorizeView` — обёртка над `AuthorizeView`: нужны `AddCascadingAuthenticationState()`,
   а в WebAssembly ещё `AddAuthorizationCore()` и `AuthenticationStateProvider`.

## Стили

Bootstrap (и его JS) не нужен ни одному компоненту, пакет его не приносит. Строкам формы
(`JoinFormRow`, `JoinFormRowFor`) не нужна и обёртка вроде `.form-horizontal`.

### Базовый слой для сайта без Bootstrap

Сайту, который не подключает Bootstrap, пакет даёт опциональный базовый слой — то, что Bootstrap 3
задавал глобально:

- `css/join-reset.css` — сброс браузерных стилей, [modern-normalize](https://github.com/sindresorhus/modern-normalize)
  3.0.1 без изменений (MIT). Отступы заголовков, абзацев и списков не обнуляет.
- `css/join-base.css` — шрифт, цвета и отступы текста, заголовков, списков, ссылок и таблиц как в
  Bootstrap 3.4.0; `b`, `strong`, `small` и моноширинный шрифт `code` тоже как в нём. Кнопки и поля
  наследуют шрифт, высоту строки и цвет текста, у кнопок курсор-рука, у неактивных галочки и
  радиокнопки — «нельзя», как в Bootstrap 3; неактивная кнопка, в отличие от него, остаётся
  браузерно-серой. Плюс видимая рамка `:focus-visible` и отключение анимаций при
  `prefers-reduced-motion`. Шрифт — переменная `--join-font-family` (Roboto, дальше стек Bootstrap);
  сам Roboto подключает `css/roboto.css`. Цвета ссылок и разделителя берутся из палитры `join-components.css`.

Подключать в таком порядке, до стилей сайта:

```html
<link rel="stylesheet" href="_content/JoinRpg.Common.WebComponents/css/join-reset.css" />
<link rel="stylesheet" href="_content/JoinRpg.Common.WebComponents/css/join-base.css" />
<link rel="stylesheet" href="_content/JoinRpg.Common.WebComponents/css/roboto.css" />
<link rel="stylesheet" href="_content/JoinRpg.Common.WebComponents/css/join-components.css" />
<!-- scoped-бандл сайта и его CSS -->
```

Оба файла лежат в каскадных слоях `@layer reset, base`, поэтому любой CSS вне слоёв — пакета,
scoped CSS компонентов, CSS сайта — перебивает их независимо от специфичности и порядка подключения.
Классов и контейнера страницы в базе нет — их задаёт сайт. Сайту с Bootstrap база не нужна: он
даёт то же самое сам Bootstrap.

## Статический SSR

Где работает компонент, объявляет атрибут `[RenderCategory]` на его классе (стандарт 19 в
[STANDARDS.md](STANDARDS.md)): `Static` и `Hybrid` можно использовать на статических страницах (без
`@rendermode`, формы постятся нативно или enhanced, биндинг через `[SupplyParameterFromForm]`),
`Interactive` — нет.

Что у статических и гибридных компонентов не работает без интерактивности:

- `JoinButton` — кнопка с `OnClick` или `AutoConfirm` неактивна; ссылка `Href` и `Submit` работают.
- `JoinMenuItem` с `OnClick` и `JoinTypedDropdownButton` без `ToLink` — пункт меню неактивен.
- `JoinPrintableBadge` — подгонка размера шрифта, если не подключить тегом `printable-badge.js`.
- `JoinPager` — `PageChanged`; вместо него переход по `PageHref`.
- `JoinEditForm` без `Static="true"` и часть возможностей `JoinDialog` — см. ниже.

### Формы

`JoinEditForm` работает без интерактивности только с `Static="true"`: форма не блокируется до загрузки
WebAssembly, `method="post"` принудительно. Без `Static` она рендерится сразу, но внутри
`<fieldset disabled>`, пока рендерер не интерактивен, — на статической странице так и останется
заблокированной. Поверх заблокированной формы видна плашка «Форма загружается, подождите…»
(текст — `LoadingMessage`).

Имя поля должно содержать полный путь привязки, иначе `[SupplyParameterFromForm] Input` его не свяжет:

- В `JoinEditForm Static` поле с `@bind-Value="Input.Email"` само получает имя `Input.Email`, как у
  штатного `InputText`. Явный `Name` должен содержать этот путь сам.
- Путь выводится только из цепочки свойств: привязка через индексатор (`Input.Items[0].Name`) не
  поддерживается.
- В обычном `EditForm` поле получает голое имя свойства (`Email`), путь задаётся явно:
  `<JoinPasswordInput @bind-Value="Input.Password" Name="Input.Password" />`.

### Пароль

`JoinPasswordInput` не выводит введённое значение в атрибут `value`, поэтому после ошибки валидации
пароль не попадает в HTML страницы, а пробелы по краям не обрезаются. Обязательный `Purpose` задаёт
`autocomplete`: `PasswordPurpose.Current` для входа и старого пароля, `PasswordPurpose.New` для нового
пароля и его повтора.

### Диалоги

`JoinDialog` на статической странице открывается разметкой (нужен скрипт из раздела
[Подключение](#подключение)): окну — атрибут `id`, кнопке открытия — `data-join-dialog-open="<id окна>"`.
Закрывают крестик, кнопка отмены из `Buttons`, элемент с `data-join-dialog-close`, Esc и
`<form method="dialog">`. `ShowModal`/`ShowModalAsync` и остальные кнопки `Buttons` требуют
интерактивности.

Форму кладут в содержимое окна, её кнопки — в `FooterContent`. Кнопке отправки
(`JoinButton Submit="true"`) в `FooterContent` ставьте `AutoProgress="false"`: прогресс снимает форма,
внутри которой лежит кнопка (`JoinEditForm` — после обработчика отправки, голый `EditForm` — на
валидации), а эта кнопка лежит вне формы, и в интерактивном острове прогресс останется до перехода на
другую страницу.

В пререндеренном острове окно, открытое до загрузки WebAssembly, закроется, когда рантайм перерисует
остров.

### Вкладки

`JoinTabs` на статической странице переключает скрипт из раздела [Подключение](#подключение). Сервер
рендерит содержимое всех доступных вкладок (без `Disabled`), но неоткрытые лежат в `<template>`:
картинки не грузятся, скрипты не выполняются. Отсюда ограничения:

- Blazor-остров внутри вкладки не запустится — островом делайте весь набор вкладок.
- Поля неоткрытых вкладок не отправляются с формой: форму держите целиком внутри одной вкладки, а не
  вокруг `JoinTabs`.
- Скрипты, которые обходят страницу при загрузке, содержимого неоткрытых вкладок не видят: например,
  jquery.validate.unobtrusive не подключит клиентскую валидацию к форме.
- При `[StreamRendering]` неоткрытая вкладка останется с содержимым первой отрисовки.

В ссылке на вкладку указывайте путь страницы (`/page#tab`): голый `#tab` браузер разрешает от
`<base href>`.

## Что зарегистрировать у себя

- `IUriLocator<UserLinkViewModel>` (`IUriLocator<T>` — из PrimitiveTypes) — ссылка на профиль пользователя.
  Обязателен для `JoinUserLink` и `JoinUserLinkEditor`: они получают его через `@inject`.
  Модель несёт опциональный `Slug` — человекочитаемый идентификатор профиля; заполняет его хост
  при маппинге своей модели, а локатор решает, строить ссылку по slug или по числовому id.
- `IUserLinkResolveClient` — превращает введённую строку (ссылку на профиль, id, vk, telegram,
  email) в пользователя для `JoinUserLinkEditor`; не нашли — киньте исключение с текстом для
  пользователя. Необязателен: без него редактор работает как обычное текстовое поле.
- `IMoveClient` — сохраняет новый порядок элементов. Обязателен, если на странице есть
  `JoinMoveControl`: компонент получает его через `@inject`.
- `AddJoinRpgWebComponents()` регистрирует `SelectorListCache` — нужен своим обёрткам над
  `JoinTypedSelector`, которые его берут: без кэша N одинаковых селекторов делают N запросов.
  Компонентам пакета он не нужен.
