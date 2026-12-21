### Ломающие изменения
- `JoinButtonGroup`: BEM-блок `join-btn-group` переименован в `join-button-group` (модификатор — `join-button-group--vertical`). Переход: стили и тесты, опиравшиеся на `join-btn-group`, перевесьте на `join-button-group`. ([#6542](https://github.com/joinrpg/joinrpg-net/issues/6542))
- `JoinButtonGroup` больше не оформляет ручные кнопки Bootstrap (`.btn`) — склеиваются только кнопки пакета (`join-button`). Переход: замените ручные `a.btn`/`button.btn` в группе на `JoinButton`, а подписи и данные выведите текстом вне группы. ([#6542](https://github.com/joinrpg/joinrpg-net/issues/6542))
- `JoinButtonGroup.Size` — `SizeStyleEnum?`, по умолчанию `null` (размер кнопок по умолчанию) вместо `Medium`. Переход: в разметке менять нечего, перекомпилируйте зависящий код. ([#6542](https://github.com/joinrpg/joinrpg-net/issues/6542))

### Добавлено
- `JoinButtonGroup` принимает прочие атрибуты (`AdditionalAttributes`, например `aria-label` или `aria-labelledby` с названием группы) и выводит их на `div[role=group]`; `class` дописывается к собственным. В режиме `SkipGroup` атрибуты не выводятся. ([#6542](https://github.com/joinrpg/joinrpg-net/issues/6542))

### Исправлено
- `JoinButtonGroup`: длинная горизонтальная группа переносится на следующую строку, а не растягивает страницу на узком экране; строки разведены отступом, скругления на стыке строк остаются срезанными. Группа в ячейке таблицы по-прежнему не переносится — таблица прокручивается. ([#5740](https://github.com/joinrpg/joinrpg-net/issues/5740))
