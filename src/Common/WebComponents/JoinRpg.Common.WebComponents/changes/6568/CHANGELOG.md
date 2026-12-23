### Ломающие изменения
- `JoinRpgTimePicker` переименован в `JoinTimePicker` без старого имени (стандарт 27). Переход: заменить `<JoinRpgTimePicker` на `<JoinTimePicker`; вне joinrpg компонент не использовался. ([#6568](https://github.com/joinrpg/joinrpg-net/issues/6568))
- `JoinRpgDatePicker`, `JoinRpgTimePicker` (теперь `JoinDatePicker`, `JoinTimePicker`): каскадный `EditContext` больше не публичное свойство. Переход: не требуется — компонент получает его от формы сам. ([#6568](https://github.com/joinrpg/joinrpg-net/issues/6568))

### Добавлено
- `JoinDatePicker`, `JoinTimePicker`: параметр `AdditionalAttributes` — прочие атрибуты (`id`, `step`, `aria-*`) выводятся на `input`; неактивность и обязательность — параметры `Disabled` и `Required` ([#6541](https://github.com/joinrpg/joinrpg-net/issues/6541)); явный `id` использует подпись `JoinFormRow`/`JoinFormRowFor`. ([#6568](https://github.com/joinrpg/joinrpg-net/issues/6568))

### Изменено
- `JoinRpgDatePicker` переименован в `JoinDatePicker` (стандарт 27); старое имя — устаревший (`[Obsolete]`) наследник с теми же параметрами (`Name`, `Value`, `Min`, `Max`…), будет удалён в следующем выпуске. Переход: заменить `<JoinRpgDatePicker` на `<JoinDatePicker`, а в `<component type="typeof(JoinRpgDatePicker)" …>` — `typeof(JoinDatePicker)`; параметры `param-Name`, `param-Value` остаются как есть. ([#6568](https://github.com/joinrpg/joinrpg-net/issues/6568))
- `JoinDatePicker`, `JoinTimePicker`: `Name` — необязательный `string?` без `[EditorRequired]`. Без него имя поля выводится из `ValueExpression` (`@bind-Value`): внутри `JoinEditForm` — с префиксом `FormName`, в `Static`-форме — полный путь привязки; явный `Name` побеждает. ([#6568](https://github.com/joinrpg/joinrpg-net/issues/6568))

### Исправлено
- `JoinTimePicker`: время с секундами (поле со `step` меньше минуты) выводится в поле с секундами, а не обрезается до минут при перерисовке. ([#6568](https://github.com/joinrpg/joinrpg-net/issues/6568))
