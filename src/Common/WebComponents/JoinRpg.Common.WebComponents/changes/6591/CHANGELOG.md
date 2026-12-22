### Ломающие изменения
- `JoinUserLinkEditor`: `Values`, `ValuesChanged` и `ValuesExpression` — `IReadOnlyList<string>` вместо `List<string>`. ([#6591](https://github.com/joinrpg/joinrpg-net/issues/6591))
  Переход: поле, привязанное к `Values`, объявить как `IReadOnlyList<string>` или копировать пришедший список (`[.. links]`).
- `JoinUserLinkEditor`: классы `join-user-link-editor-row`, `-status`, `-error` → `join-user-link-editor__row`, `__status`, `__status--error`; всё обёрнуто в корневой `div.join-user-link-editor`. ([#6591](https://github.com/joinrpg/joinrpg-net/issues/6591))
  Переход: поправить свои стили и селекторы, если они ссылались на старые классы.

### Добавлено
- `JoinUserLinkEditor`: параметры `Disabled`, `ReadOnly`, `Placeholder` и `AdditionalAttributes` (на корневой элемент). ([#6591](https://github.com/joinrpg/joinrpg-net/issues/6591))

### Изменено
- `JoinUserLinkEditor`: имя скрытого инпута без `Name` берётся из `ValuesExpression` (с областью имён `JoinEditForm`); до загрузки WebAssembly строки неактивны; у кнопки удаления — `aria-label` «Удалить ссылку», у результата проверки — `role="status"`/`role="alert"`. ([#6591](https://github.com/joinrpg/joinrpg-net/issues/6591))

### Исправлено
- `JoinUserLinkEditor` больше не меняет переданный список `Values` на месте: новый список приходит в `ValuesChanged`. ([#6537](https://github.com/joinrpg/joinrpg-net/issues/6537))
