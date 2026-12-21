### Ломающие изменения
- `EventTime` переименован в `JoinEventTime` без старого имени. Время выводится элементом `<time class="join-event-time" datetime="…">` (UTC в ISO 8601) в обёртке `Tooltip` с точными датой и временем по Москве; раньше — голым текстом. Переход: `<EventTime Model="…" />` → `<JoinEventTime Model="…" />`; стили и тесты, опиравшиеся на голый текст, — на `.join-event-time`. ([#6557](https://github.com/joinrpg/joinrpg-net/issues/6557))

### Добавлено
- `JoinEventTime` и `JoinDateRange` принимают прочие атрибуты (`AdditionalAttributes`) и выводят их на корневой элемент; `class` дописывается к собственному. ([#6557](https://github.com/joinrpg/joinrpg-net/issues/6557), [#6556](https://github.com/joinrpg/joinrpg-net/issues/6556))
- `JoinEventTime` берёт текущее время из `TimeProvider` в DI, если он зарегистрирован, иначе — системное. ([#6557](https://github.com/joinrpg/joinrpg-net/issues/6557))

### Изменено
- `DateRangeDisplay` переименован в `JoinDateRange`; старое имя — устаревший (`[Obsolete]`) наследник, будет удалён в следующем выпуске. Период выводится в `<span class="join-date-range">`, однодневный — в `<time class="join-date-range" datetime="yyyy-MM-dd">`. Если `End` раньше `Start`, границы меняются местами (раньше рендер падал с `ArgumentOutOfRangeException`). ([#6556](https://github.com/joinrpg/joinrpg-net/issues/6556))
- `JoinEventTime.Model` больше не помечен `[EditorRequired]`: `null` — осмысленное значение, компонент ничего не выводит. ([#6557](https://github.com/joinrpg/joinrpg-net/issues/6557))

### Исправлено
- `JoinEventTime`: «вчера» и «позавчера» считаются по разнице календарных дат по московскому времени, а не по длительности интервала — событие вчерашнего утра больше не подписано «позавчера»; внутри текущего дня — «N часов/минут назад»; событие до минуты в будущем (часы браузера отстают) — «только что», а не дата. ([#6535](https://github.com/joinrpg/joinrpg-net/issues/6535))
- `JoinEventTime` и `JoinDateRange` форматируют даты по-русски независимо от культуры потока: в интерактивном острове у браузера с английским языком даты больше не выводятся как «12/20/2026» или «20 December». ([#6534](https://github.com/joinrpg/joinrpg-net/issues/6534))
