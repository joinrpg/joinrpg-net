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
   как обычно). Включает общую палитру вариаций (`--join-variation-*`, без неё `JoinBadge`,
   `JoinButton`, `JoinCollapsePanel`, `JoinDropdownButton`, `JoinPanel`, иконка `JoinMessageDialog`
   теряют фон, `JoinIcon`, ошибки `JoinUserLinkEditor` и список ошибок `JoinValidationSummary` — цвет, а `JoinAvatar` — рамку), подсветку скрытых от игроков
   объектов (`--join-hidden-object-bg`, без неё `JoinUserLink` в режиме `ShowAsPrivate` без фона), цвета
   таблицы (`--join-table-*`, без них `JoinTable` и `JoinItemsTable` теряют рамки и подсветку строки),
   вид панелей `JoinPanel` и `JoinCollapsePanel` (`css/join-panel.css`, без него у панелей нет рамки
   и отступов), оформление кнопки (`css/join-button.css`: без него `JoinButton` и кнопка
   `JoinDropdownButton` не похожи на кнопки), оформление полей ввода (`css/join-input.css`: без него
   `JoinTextInput`, `JoinPasswordInput`, `JoinInputNumber`, `JoinTextArea`, `JoinMarkdownTextArea`,
   `JoinDatePicker`, `JoinTimePicker` — голые поля браузера, а сообщения об ошибках под полями — без
   цвета ошибки) и иконки:

   ```html
   <link rel="stylesheet" href="_content/JoinRpg.Common.WebComponents/css/join-components.css" />
   ```

   `css/roboto.css` — для `JoinPrintableBadge` (бейджи печатаются Roboto) или если сайту нужен этот
   шрифт. `css/variations.css` и `css/join-icons.css` остаются отдельными файлами, если нужна
   только палитра; `join-icons.css` берёт цвета иконок из палитры и без `variations.css` не работает.

3. Скрипт (подсказки `JoinTooltip`, меню `JoinDropdownButton` и его обёртки `JoinDotsMenu`,
   `JoinTypedDropdownButton`, `JoinTypedSelector` и `JoinEnumTypedSelector`, раскрытие `JoinCollapsePanel`, открытие и
   закрытие окон `JoinDialog` без интерактивности, крестик `JoinSiteBanner` без перезагрузки,
   клик по `JoinButton`, сдвинувшейся из-под курсора,
   скрытие лишнего «Показать полностью» у короткого `JoinCollapsibleText`). Blazor загружает его
   сам при старте интерактивного рантайма; на
   странице из одних статических компонентов добавьте тег. Адрес — тот же, что у Blazor: с
   MapStaticAssets `~/` в `.cshtml` и `@Assets[...]` в `App.razor`, иначе на странице с островом
   модуль выполнится дважды.

   ```html
   <script src="~/_content/JoinRpg.Common.WebComponents/JoinRpg.Common.WebComponents.lib.module.js" type="module"></script>
   ```

4. `JoinAdminAuthorizeView` — обёртка над `AuthorizeView`: нужны `AddCascadingAuthenticationState()`,
   а в WebAssembly ещё `AddAuthorizationCore()` и `AuthenticationStateProvider`.

## Стили

Bootstrap 3 пакет не приносит. Без Bootstrap (и его JS) обходятся
`JoinPanel`, `JoinItemListPanel`, `JoinButton`, `JoinBadge`, `JoinRegionBadge`, `JoinCollapsePanel`, `JoinCollapsibleText`, `JoinAlert` (и рендерящие его `JoinLoadingMessage` и `JoinErrorMessage`),
`JoinInputNumber`, `JoinTextInput`, `JoinPasswordInput`, `JoinTextArea`, `JoinMarkdownTextArea`, `JoinDatePicker`, `JoinTimePicker`, `JoinDescription`, `JoinFormRow` и `JoinFormRowFor`, `JoinTooltip`, `JoinTypedSelector` и `JoinEnumTypedSelector`, `JoinDropdownButton` и его обёртки `JoinDotsMenu` и
`JoinTypedDropdownButton`, `JoinDialog` и `JoinMessageDialog`, `JoinIcon` и тег-хелпер `<join-icon />`, `JoinUserLinkEditor`, `JoinMoveControl`, `JoinEnumRadioGroup`, `JoinTable` и `JoinItemsTable<TItem>`, `JoinPager`, `JoinCheckbox`, `JoinAvatar`,
`JoinEditForm`, `JoinValidationSummary`, `JoinAdminAuthorizeView`, `JoinSiteBanner`, `JoinSupportInfoPanel`, `JoinEmailLink`.
Строка формы (`JoinFormRow`, `JoinFormRowFor`) самодостаточна — обёртка вокруг формы не нужна, и за
родителя она не выходит: отступ ±15px контейнера Bootstrap ей не нужен.

### Базовый слой для сайта без Bootstrap

Сайту, который не подключает Bootstrap, пакет даёт опциональный базовый слой — то, что Bootstrap 3
задавал глобально:

- `css/join-reset.css` — сброс браузерных стилей, [modern-normalize](https://github.com/sindresorhus/modern-normalize)
  3.0.1 без изменений (MIT): `box-sizing: border-box` для всех элементов, `body` без отступа, единый
  шрифт полей ввода. Отступы заголовков, абзацев и списков не обнуляет.
- `css/join-base.css` — метрики страницы как в Bootstrap 3.4.0: `body` 14px / 1.42857 цветом #333 на
  белом, ссылки без подчёркивания (подчёркивание при наведении), размеры и отступы `h1`–`h6`, отступы
  `p`, `ul`, `ol`, `hr`, жирный `label`, `code`, таблица без зазоров между ячейками, картинки не шире
  родителя, видимая рамка `:focus-visible`, без анимаций при `prefers-reduced-motion`. Шрифт —
  переменная `--join-font-family` (Roboto, дальше стек Bootstrap); сам Roboto подключает
  `css/roboto.css`. Цвета ссылок и разделителя берутся из палитры `join-components.css`.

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
`Interactive` — нет. Исключения внутри статических и гибридных компонентов: у `JoinButton` без
интерактивности работают ссылка `Href` и `Submit`, а кнопка с `OnClick` или `AutoConfirm` неактивна;
выбор пункта `JoinTypedDropdownButton` без `ToLink` срабатывает только в интерактивном режиме; у `JoinPager`
`PageChanged` срабатывает только в интерактивном режиме, без него — переход по `PageHref`;
`JoinEditForm` работает без интерактивности только с `Static="true"` (не блокируется до загрузки
WebAssembly, `method="post"` принудительно). Внутри
такой формы поле с `@bind-Value="Input.Email"` получает имя `Input.Email` — полный путь привязки,
как у штатного `InputText`: только так `[SupplyParameterFromForm] Input` его свяжет. Явный `Name`
(например, у `JoinTextInput`) должен содержать этот путь сам. Путь выводится только из цепочки
свойств: привязка через индексатор (`Input.Items[0].Name`) не поддерживается. Внутри обычного
`EditForm` (не `JoinEditForm Static`) области имён нет и поле получает голое имя свойства (`Email`) —
там путь задаётся явно: `<JoinPasswordInput @bind-Value="Input.Password" Name="Input.Password" />`.
Остальные поля ввода на статических страницах не проверялись.

`JoinDialog` на статической странице открывается разметкой: окну — атрибут `id`, кнопке открытия —
`data-join-dialog-open="<id окна>"`; закрывают крестик, кнопка отмены из `Buttons`, элемент с
`data-join-dialog-close`, Esc и `<form method="dialog">` (нужен скрипт из пункта 3). Форму кладут в
содержимое окна, её кнопки — в `FooterContent`. У кнопки отправки (`JoinButton Submit="true"`) в таком окне
ставьте `AutoProgress="false"`, иначе в интерактивном острове она останется в прогрессе. Прогресс кнопки
`Submit` снимает форма, внутри которой лежит кнопка: `JoinEditForm` держит его до конца обработчика отправки,
голый `EditForm` снимает на валидации. Кнопка в `FooterContent` лежит вне формы, и до неё не доходит ни то,
ни другое, поэтому её прогресс снимет только переход на другую страницу. `ShowModal`/`ShowModalAsync`
и остальные кнопки `Buttons` требуют интерактивности. В пререндеренном острове окно, открытое до загрузки
WebAssembly, закроется, когда рантайм перерисует остров.

Для пароля — `JoinPasswordInput`: введённое значение не выводится в атрибут `value`, поэтому после
ошибки валидации пароль не попадает в HTML страницы, а пробелы по краям не обрезаются.
Обязательный `Purpose` задаёт `autocomplete`: `PasswordPurpose.Current` для входа и старого пароля,
`PasswordPurpose.New` для нового пароля и его повтора.
`JoinEditForm` без `Static` требует интерактивности: форма рендерится сразу, но внутри
`<fieldset disabled>`, пока рендерер не интерактивен, — на статической странице она так и останется
заблокированной. Пока форма заблокирована, поверх неё видна плашка «Форма загружается, подождите…»
(текст — `LoadingMessage`).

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
