# Дизайн: JoinTable + JoinItemsTable<TItem> вместо JoinTableSimple/JoinBorderedTable, без Bootstrap 3

Дата: 2026-12-01 (v2 — после спайка и решения удалить старые компоненты)
Закрывает: #6131, #6132 (часть эпика #6147 «WebComponents: убрать зависимость от Bootstrap 3»)
Образец: PR #6160 (`JoinPanel`) — свои классы `join-*`, scoped CSS со значениями 1:1 из
Bootstrap 3.4.0, тесты на классы, README + CHANGELOG, демо в WebComponentBook.

## Зачем

`JoinTableSimple` рендерит `<table class="table">`, `JoinBorderedTable<TItem>` —
`<table class="table table-bordered table-hover">`: без Bootstrap CSS таблицы не имеют
ни разделителей строк, ни отступов ячеек. Оба компонента — публичный API пакета
`JoinRpg.Common.WebComponents` (7 и 10 использований в разметке репозитория).

Вместо точечного переноса стилей в два scoped CSS (дублирование ~30 общих строк)
заводим два новых компонента с общим CSS и настройками, старые удаляем, все
использования в репозитории переписываем. Внешний потребитель пакета —
bastilia-rating — табличные компоненты **не использует** (проверено поиском по коду),
issue там не нужен; миграция внешних потребителей — через CHANGELOG.

## Решение (согласовано с @leotsarev)

Два новых публичных компонента:

- **`JoinTable`** (неgeneric, razor) — фрагменты `TableHeader` (ячейки одной строки
  заголовка; компонент оборачивает их в `<tr>`), `TableBody`; настройки `Bordered`,
  `Hover`, `Responsive` (все bool; `Responsive` default `true`, как у JoinTableSimple).
  Владеет всем CSS таблиц (`JoinTable.razor.css`).
- **`JoinItemsTable<TItem>`** — наследник `JoinTable` в `.cs`-файле: добавляет
  `Items` (`IReadOnlyList<TItem>`, EditorRequired), `ItemTemplate`
  (`RenderFragment<TItem>`, EditorRequired), `EmptyContent`. Тело таблицы компонует
  из `Items` в `OnParametersSet`; установка `TableBody` снаружи у generic-версии —
  ошибка (fail-fast guard), в XML-доке — «не использовать».

`JoinTableSimple` и `JoinBorderedTable<TItem>` **удаляются** (ломающее изменение,
процесс — по docs/nuget-packages.md).

### Почему два имени, а не `JoinTable` + `JoinTable<TItem>`

Спайк (сборка WebComponentBook): Razor не разрешает одноимённую пару — RZ10012
«cannot be disambiguated between generic and non-generic versions» на любом
неgeneric-использовании (его параметры — подмножество параметров наследника).
Обход «разные имена параметров» хрупкий: использование только с общими параметрами
снова даёт RZ10012. Поэтому generic-версия — под отдельным именем.

### Почему наследование, а не композиция

Наследник переиспользует разметку и scoped CSS базы: спайк-bUnit подтвердил, что
`<table>`, отрендеренный `JoinItemsTable<TItem>`, несёт scope-атрибут
`JoinTable.razor.css` — стили работают без дублирования. Тип `TItem` выводится из
`Items`/`ItemTemplate`, явный `@typeparam` в разметке не нужен (проверено сборкой).

## Цели

- `JoinTable` и `JoinItemsTable<TItem>` с настройками `Bordered`/`Hover`/`Responsive`,
  scoped CSS — 1:1 из Bootstrap 3.4.0 `.table` / `.table-bordered` / `.table-hover` /
  `.table-responsive`; классы `join-table`, `join-table--bordered`,
  `join-table--hover`, `join-table-responsive` (последнее имя уже существует).
- Все 17 использований переписаны; `JoinTableSimple`/`JoinBorderedTable` удалены
  вместе с тестами и строками PublicAPI.
- Демо обоих компонентов в WebComponentBook — на страницах «с Bootstrap» и
  `/no-bootstrap` (критерий готовности эпика).
- Тесты новых компонентов; потребительские тесты с селекторами Bootstrap-классов
  обновлены.

## Не-цели

- Сырые `<table class="table">` в razor/cshtml `src/Web` (~20 файлов) — это разметка
  страниц портала, живущих с Bootstrap 3; не компоненты пакета, не трогаем.
- `.table-striped`, `.table-condensed`, раскраска строк, `caption` — не используются.
  «Полосы» из #6131 — разделители строк (`border-top`), не striped.
- `JoinPager` (#6133), `JoinPanelWithList` (#6130) — свои issue эпика.
- Issue в bastilia-rating — компоненты там не используются.

## Детали реализации

### Компоненты

Новые файлы: `JoinTable.razor`, `JoinTable.razor.css`, `JoinItemsTable.cs`.
Удаляются: `JoinTableSimple.razor(.css)`, `JoinBorderedTable.razor(.css)`.
Правило `::deep td:has(> .price-value) { text-align: right }` из
`JoinBorderedTable.razor.css` — про выравнивание цен; на него полагаются только три
финансовых компонента (MasterBalanceTable, ExpenseSummaryTable, ExpensesGrid —
остальные `PriceElement` в таблицах не выводят), у всех есть свои `.razor.css` —
правило переезжает в них.

`JoinItemsTable<TItem>`:

```csharp
public class JoinItemsTable<TItem> : JoinTable
{
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; }
    [Parameter, EditorRequired] public RenderFragment<TItem> ItemTemplate { get; set; }
    [Parameter] public RenderFragment? EmptyContent { get; set; }
    // OnParametersSet: guard на TableBody снаружи → InvalidOperationException;
    // иначе TableBody = закэшированный фрагмент итерации Items (+EmptyContent).
}
```

### CSS (значения 1:1 из bootstrap.css 3.4.0)

Ячейки приходят из фрагментов родителя — правила для `th`/`td`/`tr` через `::deep`:

- `.join-table`: `width/max-width: 100%`, `margin-bottom: 20px`,
  `border-collapse: collapse`, `border-spacing: 0` (без normalize браузерный дефолт
  `separate` удвоит бордеры).
- `.join-table ::deep th, ::deep td`: `padding: 8px`, `line-height: 1.42857143`,
  `vertical-align: top`, `border-top: 1px solid #ddd`; `th { text-align: left }`.
- `thead th`: `vertical-align: bottom`, `border-bottom: 2px solid #ddd`;
  `thead:first-child tr:first-child th/td { border-top: 0 }`;
  `tbody + tbody { border-top: 2px solid #ddd }`.
- `--bordered`: рамка таблицы и всех ячеек `1px solid #ddd`, у `thead`-ячеек
  `border-bottom-width: 2px`.
- `--hover`: `::deep tbody tr:hover { background-color: #f5f5f5 }`.
- `join-table-responsive` + медиа-запрос `max-width: 767px` — переезжают из
  `JoinTableSimple.razor.css` без изменений.

### Миграция использований

`JoinTableSimple` → `JoinTable` (7 файлов: RoomTypeListPage, MasterSubscribeList,
BadgeTemplateList, BadgeTemplateEditForm, FinanceFeeSettingsPanel,
FinancePaymentTypesPanel, FieldValuesListControl и др.) — чистый rename, имена
параметров (`TableHeader`/`TableBody`/`Responsive`) совпадают, включая
`Responsive="false"` в BadgeTemplateEditForm.

`JoinBorderedTable` → `JoinItemsTable` (10 файлов: MasterBalanceTable,
ExpenseSummaryTable, ExpensesGrid, ClaimsGrid, NotificationDashboard,
AdvertisementSchedulesGrid, AdvertisementChannelsGrid, AdminProjectGrid,
RoomTypeRoomsControl, OAuthClients):

- `Items`/`ItemTemplate`/`Context`/`EmptyContent` — без изменений;
- `HeadContent` с `<tr><th>…</th></tr>` → `TableHeader` с ячейками без `<tr>`
  (все 10 — однострочные заголовки, проверено);
- добавить `Bordered="true" Hover="true"` (бывший вид);
- обёртка `join-table-responsive` появится у всех (default `Responsive=true`):
  выпадающих меню в ячейках нет ни в одном использовании (проверено) — обёртка
  безопасна и желательна (мобильная прокрутка); отметить в PR как визуальное
  изменение.

### Тесты

- `JoinTableSimpleTest`/`JoinBorderedTableTest` → новые `JoinTableTest` (настройки,
  обёртка, отсутствие Bootstrap-классов) и `JoinItemsTableTest` (итерация,
  EmptyContent, guard на TableBody, scope-атрибут базы).
- Потребительские тесты: `MasterBalanceTableTest.cs:57` — `table-bordered` →
  `join-table--bordered`; остальные селекторы — по тегу `table`, не ломаются
  (FinanceFeeSettingsPanelTest, FinancePaymentTypesPanelTest). ClaimRestore-тесты
  относятся к сырым HTML-таблицам — не трогаем.

### Ломающее изменение (процесс)

- CHANGELOG «Не выпущено» → «Ломающие изменения»: удалены `JoinTableSimple` и
  `JoinBorderedTable<TItem>`; «Переход:» — таблица маппинга параметров на
  `JoinTable`/`JoinItemsTable<TItem>`. Плюс «Добавлено»: оба новых компонента.
  Без записи CI-job «NuGet changelog» падает (PublicAPI меняется).
- `*REMOVED*`-строки в `PublicAPI.Unshipped.txt` и новые строки — через
  `pwsh scripts/Update-PublicApi.ps1`.
- `CompatibilitySuppressions.xml` рядом с `.csproj` — командой из
  docs/nuget-packages.md (CP0002 на удалённые типы).

### Демо и документация

- `JoinTableDemo` (простая / bordered / hover / responsive-off) и
  `JoinItemsTableDemo` (items, EmptyContent, цены) — в `AllDemos.razor`.
- README «Стили»: таблицы уходят из списка зависимых от Bootstrap; `JoinTable` и
  `JoinItemsTable` — в список независимых.

## Риски

- Внешний CSS на `.table` внутри компонентов: в `src` только `site.css` портала
  (`.table .btn-group`) для `.cshtml`-страниц — razor-потребители `btn-group` в
  таблицах не используют.
- Вид при подключённом Bootstrap не меняется: класс `table` снят, правила Bootstrap
  перестают матчиться, наши значения идентичны. Проверка — демо-страницы «с
  Bootstrap» и `/no-bootstrap` рядом.
- Новая обёртка `join-table-responsive` у бывших JoinBorderedTable-таблиц: меняет
  DOM (div вокруг таблицы) — проверить визуально страницы ClaimsGrid и финансов.

## Проверка и PR

- `dotnet build` (PublicAPI RS0016/RS0017, CP* упаковка), `dotnet test`:
  JoinRpg.Common.WebComponents.Test, JoinRpg.Web.Finances.Test,
  JoinRpg.Web.ProjectMasterTools.Test, JoinRpg.Web.Claims.Test (если есть),
  IdPortal-тесты при наличии; `dotnet format --verify-no-changes --severity warn`.
- Визуально: WebComponentBook `/` и `/no-bootstrap`.
- Один PR (`Closes #6131, #6132`); ревью субагентом `pr-reviewer` до `gh pr create`.
