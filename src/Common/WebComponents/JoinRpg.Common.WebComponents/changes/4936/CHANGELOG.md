### Добавлено
- `WellFormedEmailAttribute` — атрибут валидации email поверх `Email.IsWellFormed`: строже `EmailAddressAttribute` (отвергает, например, `user.@example.com`), пробелы по краям и пустое значение не считает ошибкой. Ставить на поля, из которых адрес сохраняется (регистрация, смена email), а не на форму входа. ([#4936](https://github.com/joinrpg/joinrpg-net/issues/4936))
