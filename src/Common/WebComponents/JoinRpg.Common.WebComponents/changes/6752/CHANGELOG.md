### Добавлено
- `JoinTypedSelector.Field`: поле модели для обёртки с одиночным значением — по нему список показывает ошибку валидации, когда `ValuesExpression` не подходит. ([#6752](https://github.com/joinrpg/joinrpg-net/pull/6752))
- `JoinInputNumber.HasParsingError`: в поле набрано то, что не разобралось в число, — чтобы форма не приняла его за пустое. ([#6752](https://github.com/joinrpg/joinrpg-net/pull/6752))

### Изменено
- `JoinFormDialog`: кнопка отправки активна и у невалидной формы. Клик показывает ошибки сразу у всех полей, ставит фокус на первое из них и не закрывает окно; раньше кнопка была неактивна, а ошибки у нетронутых полей не показывались. ([#6752](https://github.com/joinrpg/joinrpg-net/pull/6752))

### Исправлено
- `JoinInputNumber`: непонятный ввод в nullable-поле (например, «2.5» в целом) добавляет в `EditContext` ошибку `ParsingErrorMessage`, а набранное остаётся в поле; раньше он молча становился пустым значением. ([#6752](https://github.com/joinrpg/joinrpg-net/pull/6752))
