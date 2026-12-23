### Ломающие изменения
- Параметр разметки подсказки `Tooltip.TooltipContent` переименован в `TitleContent` (единый словарь параметров, стандарт 9) — и у `JoinTooltip`, и у устаревшего `Tooltip`. Переход: `<TooltipContent>…</TooltipContent>` → `<TitleContent>…</TitleContent>`. Параметр `JoinBadge.TooltipContent` не менялся. ([#6565](https://github.com/joinrpg/joinrpg-net/issues/6565))
- Классы разметки подсказки приведены к BEM (стандарт 2): `join-tooltip-container` → `join-tooltip`, `join-tooltip-block` → `join-tooltip--block`, `join-tooltip-target` → `join-tooltip__target` (теперь и у строчной цели), всплывающий элемент `join-tooltip` → `join-tooltip__popup`. Переход: поправьте стили и тесты, которые ищут эти классы. ([#6565](https://github.com/joinrpg/joinrpg-net/issues/6565))

### Добавлено
- `JoinTooltip.AdditionalAttributes`: прочие атрибуты выводятся на корень подсказки, `class` дописывается к собственным классам. ([#6565](https://github.com/joinrpg/joinrpg-net/issues/6565))
- Цвета подсказки — переменные палитры `--join-tooltip-color`, `--join-tooltip-bg`, `--join-tooltip-border`, `--join-tooltip-shadow` в `css/variations.css`. ([#6565](https://github.com/joinrpg/joinrpg-net/issues/6565))

### Изменено
- `Tooltip` переименован в `JoinTooltip` (стандарт 27). Старое имя оставлено наследником с `[Obsolete]` на один выпуск и будет удалено в следующем. Переход: замените `<Tooltip …>` на `<JoinTooltip …>`. ([#6565](https://github.com/joinrpg/joinrpg-net/issues/6565))

### Исправлено
- Подсказка доступна с клавиатуры: если внутри цели нет фокусируемого элемента (текст, иконка, бейдж, неактивная кнопка), скрипт пакета ставит цели `tabindex="0"`, и подсказка показывается по фокусу; когда фокусируемое содержимое появляется, лишняя остановка снимается. ([#5293](https://github.com/joinrpg/joinrpg-net/issues/5293))
- Подсказка связана с целью через `aria-describedby` (у цели и у фокусируемых элементов внутри неё) — экранный диктор читает её, хотя до показа она скрыта. У активной кнопки меню `JoinDropdownButton` подсказка лежит внутри `<summary>`: `aria-describedby` получает сам `<summary>` (если подсказка не стала уже его именем), лишней остановки табуляции у цели нет, а подсказка показывается по фокусу на кнопке и при наведении на её отступы. ([#6565](https://github.com/joinrpg/joinrpg-net/issues/6565))
