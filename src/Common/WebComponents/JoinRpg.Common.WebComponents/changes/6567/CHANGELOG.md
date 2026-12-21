### Ломающие изменения
- `CheckboxInput` переименован в `JoinCheckbox` (стандарт 27); свойство `FieldIdentifier` больше не публичное. Переход: заменить `<CheckboxInput` на `<JoinCheckbox`. ([#6567](https://github.com/joinrpg/joinrpg-net/issues/6567))

### Изменено
- `JoinCheckbox`: `ValueExpression` необязателен — без него галочка работает (без уведомления `EditContext`); `Name` — `string?` без `[Obsolete]`, явное значение побеждает имя из привязки; у чекбокса класс `join-checkbox`, переданный `class` дописывается к нему. ([#6567](https://github.com/joinrpg/joinrpg-net/issues/6567))
- `BooleanRequiredAttribute`: документация на русском. ([#6567](https://github.com/joinrpg/joinrpg-net/issues/6567))

### Исправлено
- `JoinCheckbox`: изменение `Value` снаружи отражается в галочке и в скрытом поле отключённой галочки. ([#6532](https://github.com/joinrpg/joinrpg-net/issues/6532))
