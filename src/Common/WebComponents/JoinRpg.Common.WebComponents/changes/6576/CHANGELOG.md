### Добавлено
- `JoinItemListPanel`: параметр `AdditionalAttributes` — атрибуты выводятся на корневой `<section>`, `class` дописывается к классам карточки. ([#6576](https://github.com/joinrpg/joinrpg-net/issues/6576))
- `JoinItemListPanel`: параметр `HeadingLevel` — уровень заголовка карточки от 1 до 6 (по умолчанию 3, как раньше). ([#6576](https://github.com/joinrpg/joinrpg-net/issues/6576))
- `JoinItemListPanel`: параметр `CountLabel` — подпись счётчика для экранного диктора (по умолчанию «Записей:»). ([#6576](https://github.com/joinrpg/joinrpg-net/issues/6576))
- Переменные палитры `--join-surface-bg`, `--join-surface-muted-bg`, `--join-shadow-card`, `--join-divider`, `--join-text-secondary`, `--join-label-color`. ([#6576](https://github.com/joinrpg/joinrpg-net/issues/6576))
### Изменено
- `JoinButton`: неактивный вид — по `:disabled`, а не по атрибуту `disabled`, поэтому кнопка выглядит неактивной и внутри `<fieldset disabled>`. `JoinItemListPanel` больше не повторяет это оформление в своём CSS и не стилизует чужие кнопки в действиях. ([#6576](https://github.com/joinrpg/joinrpg-net/issues/6576))
- `JoinItemListPanel`: цвета — из палитры; заглушка пустого списка — цветом `--join-text-secondary` (#666 вместо #767676). ([#6576](https://github.com/joinrpg/joinrpg-net/issues/6576))
