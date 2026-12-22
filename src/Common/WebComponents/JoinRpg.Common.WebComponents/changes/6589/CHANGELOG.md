### Ломающие изменения
- `EnumSelector` переименован в `JoinEnumSelector`; `SelectedValue` / `SelectedValueChanged` / `SelectedValueExpression` → `Value` / `ValueChanged` / `ValueExpression`; `Name` стал `string?`; каскадный `EditContext` больше не публичный; убрана перегрузка `OnInitialized`. Переход: `<EnumSelector @bind-SelectedValue="x" />` → `<JoinEnumSelector @bind-Value="x" />`; стили по селектору `select` внутри компонента — на класс `join-enum-selector`. ([#6589](https://github.com/joinrpg/joinrpg-net/issues/6589))

### Добавлено
- `JoinEnumSelector`: параметры `Disabled` и `AdditionalAttributes` (выводятся на `<select>`, переданный `class` дописывается к собственному `join-enum-selector`, явный `id` получает подпись `JoinFormRowFor`). ([#6589](https://github.com/joinrpg/joinrpg-net/issues/6589))
- `variations.css`: переменные полей ввода `--join-input-color`, `--join-input-bg`, `--join-input-border`, `--join-input-disabled-bg` (как `.form-control` в Bootstrap 3). ([#6589](https://github.com/joinrpg/joinrpg-net/issues/6589))

### Исправлено
- `JoinEnumSelector`: без явного `Name` у `<select>` выводится имя поля из `ValueExpression` (с префиксом формы внутри `JoinEditForm`) — раньше атрибута `name` не было, и обычная форма поле не постила. ([#6533](https://github.com/joinrpg/joinrpg-net/issues/6533))
- `JoinEnumSelector`: выбор пункта внутри `EditForm` без `ValueExpression` больше не падает с `ArgumentNullException`; `EditContext` уведомляется, только если выражение задано, и о поле текущей модели. ([#6533](https://github.com/joinrpg/joinrpg-net/issues/6533))
- `JoinEnumSelector`: значение, изменённое снаружи, переключает список и тогда, когда пользователь уже выбирал этот пункт руками (`value` на `<select>`). ([#6589](https://github.com/joinrpg/joinrpg-net/issues/6589))
