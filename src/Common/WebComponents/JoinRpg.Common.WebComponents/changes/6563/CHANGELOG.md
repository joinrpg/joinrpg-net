### Ломающие изменения
- `RegionBadge` переименован в `JoinRegionBadge` (стандарт 27). Переход: замените `<RegionBadge` на `<JoinRegionBadge`; вне joinrpg компонент не использовался. ([#6563](https://github.com/joinrpg/joinrpg-net/issues/6563))

### Добавлено
- `JoinRegionBadge.AdditionalAttributes` — прочие атрибуты (`id`, `data-*`, `aria-*`) выводятся на бейдж. ([#6563](https://github.com/joinrpg/joinrpg-net/issues/6563))

### Изменено
- `JoinRegionBadge.Variation` по умолчанию `null`; `null`, в том числе заданный явно, даёт вид бейджа региона по умолчанию (`Info`), а не серый бейдж. Серый — `VariationStyleEnum.None`. ([#6563](https://github.com/joinrpg/joinrpg-net/issues/6563))

### Исправлено
- `RegionDisplay`: «Ставропольский край» — со строчной «к», как остальные края. ([#6563](https://github.com/joinrpg/joinrpg-net/issues/6563))
