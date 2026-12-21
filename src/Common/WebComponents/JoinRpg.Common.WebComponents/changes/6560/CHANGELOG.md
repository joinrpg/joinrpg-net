### Ломающие изменения
- `JoinBadge`: параметры переименованы по единому словарю (стандарт 9): `Text` → `Label`, `TooltipContent` → `TitleContent`, `InputAttributes` → `AdditionalAttributes` (тип — `IReadOnlyDictionary<string, object>?`, стандарт 7). Переход: `<JoinBadge Text="…">` → `<JoinBadge Label="…">`, `<TooltipContent>` внутри бейджа → `<TitleContent>`, `Param-Text` в `<component type="typeof(JoinBadge)">` → `Param-Label`. ([#6560](https://github.com/joinrpg/joinrpg-net/issues/6560))
- `JoinBadge`: если заданы и `Label`, и `ChildContent`, выводится только `ChildContent` (раньше — оба подряд); подпись из `ForExpression` выводится, только если не заданы ни `Label`, ни `ChildContent` (стандарт 10). Переход: соберите содержимое в одном параметре. ([#6560](https://github.com/joinrpg/joinrpg-net/issues/6560))

### Добавлено
- Переменные палитры `--join-variation-default-label-color` (текст бейджа по умолчанию) и `--join-print-border` (рамка цветных меток при печати) в `css/variations.css`. ([#6560](https://github.com/joinrpg/joinrpg-net/issues/6560))

### Изменено
- `JoinBadge.Title` — `string?`: `null` и пустая строка означают «без подсказки». ([#6560](https://github.com/joinrpg/joinrpg-net/issues/6560))
- `JoinBadge`: цвет текста и рамки при печати берутся из палитры (`css/variations.css`), отступы по бокам — у класса `.join-badge`, а не у всех `span` компонента; вид не изменился. ([#6560](https://github.com/joinrpg/joinrpg-net/issues/6560))

### Исправлено
- `JoinBadge`: переданный атрибут `class` терялся — теперь он дописывается к собственным классам бейджа. ([#6560](https://github.com/joinrpg/joinrpg-net/issues/6560))
