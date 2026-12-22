### Добавлено
- `JoinAlert`, `JoinLoadingMessage`, `JoinErrorMessage`: параметр `AdditionalAttributes` — прочие атрибуты (`id`, `role`, `data-*`) выводятся на корень алерта, `class` дописывается. ([#6574](https://github.com/joinrpg/joinrpg-net/issues/6574))
### Изменено
- `JoinErrorMessage` выводит `role="alert"`, `JoinLoadingMessage` — `role="status"`; переданный атрибутом `role` заменяет собственный. ([#6574](https://github.com/joinrpg/joinrpg-net/issues/6574))
- Тексты по умолчанию: «Идет загрузка…» и «Произошла ошибка…» (с многоточием). ([#6574](https://github.com/joinrpg/joinrpg-net/issues/6574))
- `JoinAlert`: обёртка текста рядом с иконкой получила класс `join-alert__content`; `Variation` по умолчанию — `null` вместо `VariationStyleEnum.None` (вид тот же). ([#6574](https://github.com/joinrpg/joinrpg-net/issues/6574))
