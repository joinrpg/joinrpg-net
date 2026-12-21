### Ломающие изменения
- `TypedSelector` переименован в `JoinTypedSelector`. Переход: `<TypedSelector …>` → `<JoinTypedSelector …>`, `TypedSelector<TKey, TItem>` → `JoinTypedSelector<TKey, TItem>`. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- `JoinTypedSelector`: привязка `SelectedValues` / `SelectedValuesChanged` переименована в `Values` / `ValuesChanged` (стандарт 12). Переход: `SelectedValues="…"` → `Values="…"`, `@bind-SelectedValues` → `@bind-Values`. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- `JoinTypedSelector`: BEM-блок `join-select` переименован в `join-typed-selector` (`join-typed-selector__list`, `join-typed-selector__item` и т. д.), атрибут `data-join-select-static` — в `data-join-typed-selector-static`. Переход: стили и тесты, опиравшиеся на `join-select`, перевесьте на `join-typed-selector`. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))

### Добавлено
- `JoinTypedSelector.ValuesExpression`: имя поля выводится из привязки (с префиксом формы `JoinEditForm`), выбор уведомляет `EditContext`. Без выражения список работает, как раньше. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- `JoinTypedSelector.Disabled`: отключает все пункты и не даёт раскрыть список. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- `JoinTypedSelector.AdditionalAttributes`: прочие атрибуты выводятся на корневой `<details>`, `class` и `style` дописываются к собственным. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- `JoinTypedSelector.SearchPlaceholder` и `SearchLabel` — переопределяемые подсказка и `aria-label` поля поиска. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- Переменные полей ввода (`--join-input-color`, `--join-input-bg`, `--join-input-border`, `--join-input-disabled-bg`) и меню (`--join-menu-bg`, `--join-menu-border`, `--join-menu-shadow`, `--join-menu-item-color`, `--join-menu-item-hover-color`, `--join-menu-item-hover-bg`) в `css/variations.css`. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))

### Изменено
- `JoinTypedSelector.Items` больше не помечен `[EditorRequired]`: `null` — список ещё грузится. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
- `JoinTypedSelector`: цвета — из палитры `css/variations.css`, а не литералы. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))

### Исправлено
- `JoinTypedSelector`: у нижнего края окна панель раскрывается вверх, если снизу ей не хватает места, а сверху его больше (как `dropupAuto` у bootstrap-select). ([#5899](https://github.com/joinrpg/joinrpg-net/issues/5899))
- `JoinTypedSelector` внутри отключённого `<fieldset>` больше не раскрывается кликом по подписи `FormRow`. ([#6593](https://github.com/joinrpg/joinrpg-net/issues/6593))
