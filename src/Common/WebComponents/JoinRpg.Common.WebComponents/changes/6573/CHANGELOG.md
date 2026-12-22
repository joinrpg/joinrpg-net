### Ломающие изменения
- `TimeZoneSelector` переименован в `JoinTimeZoneSelector` (стандарт 27). Переход: `<TimeZoneSelector …>` → `<JoinTimeZoneSelector …>`. ([#6573](https://github.com/joinrpg/joinrpg-net/issues/6573))
- `JoinTimeZoneSelector.EditContext` больше не публичный: это каскадный параметр, задавать его снаружи не нужно. Переход: уберите обращения к свойству — форма передаёт `EditContext` сама. ([#6573](https://github.com/joinrpg/joinrpg-net/issues/6573))

### Добавлено
- `JoinTimeZoneSelector.EmptyText` и `Width` — переопределяемые текст пустого пункта (по умолчанию «(не выбран)») и ширина (по умолчанию `26em`). ([#6573](https://github.com/joinrpg/joinrpg-net/issues/6573))
- `JoinTimeZoneSelector.Disabled`: список неактивен, пояс не выбрать. ([#6573](https://github.com/joinrpg/joinrpg-net/issues/6573))
- `JoinTimeZoneSelector.AdditionalAttributes`: прочие атрибуты выводятся на корень списка, `class` дописывается к собственному `join-time-zone-selector`. ([#6573](https://github.com/joinrpg/joinrpg-net/issues/6573))

### Исправлено
- `JoinTimeZoneSelector`: имя поля из `ValueExpression` учитывает форму — префикс `FormName` внутри `JoinEditForm` и полный путь привязки в статической форме (`Static="true"`). Раньше выводилось голое имя свойства, и статическая форма не связывала поле с моделью. ([#6573](https://github.com/joinrpg/joinrpg-net/issues/6573))
