### Ломающие изменения
- `EnumRadioButtonGroup` переименован в `JoinEnumRadioGroup` (стандарт 27), без устаревшего наследника. Привязка — `Value` / `ValueChanged` / `ValueExpression` вместо `SelectedValue` / `SelectedValueChanged` / `SelectedValueExpression`, список показываемых значений — `Items` вместо `Values`. Переход: `<EnumRadioButtonGroup @bind-SelectedValue="…" />` → `<JoinEnumRadioGroup @bind-Value="…" />`, `Values=` → `Items=`. ([#6588](https://github.com/joinrpg/joinrpg-net/issues/6588))
- `JoinEnumRadioGroup`: каскадный `EditContext` больше не публичный. ([#6588](https://github.com/joinrpg/joinrpg-net/issues/6588))
- `JoinEnumRadioGroup`: классы `join-enum-radio` заменены на BEM-блок `join-enum-radio-group` с элементами `__item`, `__label`, `__input` (стандарт 2). Переход: перевесьте стили и тесты хоста на новые классы. ([#6588](https://github.com/joinrpg/joinrpg-net/issues/6588))

### Добавлено
- `JoinEnumRadioGroup`: `Disabled` — отключить все варианты (выбранное значение постится скрытым полем), `AdditionalAttributes` — прочие атрибуты корня группы, переданный `class` дописывается к `join-enum-radio-group`. ([#6588](https://github.com/joinrpg/joinrpg-net/issues/6588))

### Изменено
- `JoinEnumRadioGroup`: варианты обёрнуты в общий корень `<div class="join-enum-radio-group" role="radiogroup">`. Имя поля без явного `Name` выводится из `ValueExpression` с учётом формы (`InputNameScope`: префикс `FormName` в `JoinEditForm`, полный путь привязки в `Static`-форме); без `Name` и выражения радиокнопки получают общее сгенерированное имя и группируются браузером. `Name` стал необязательным (`string?`). ([#6588](https://github.com/joinrpg/joinrpg-net/issues/6588))

### Исправлено
- Группа радиокнопок в `FormRow` / `FormRowFor` осталась без подписи для экранного диктора: теперь подпись строки даёт ей доступное имя через `aria-labelledby`. ([#5444](https://github.com/joinrpg/joinrpg-net/issues/5444))
