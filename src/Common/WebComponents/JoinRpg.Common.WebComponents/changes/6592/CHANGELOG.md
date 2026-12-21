### Ломающие изменения
- `TypedDropdownButton` переименован в `JoinTypedDropdownButton` (стандарт 27), параметр `Style` — в `Variation` (стандарт 9). Переход: заменить имя компонента и параметра в разметке. ([#6592](https://github.com/joinrpg/joinrpg-net/issues/6592))

### Добавлено
- `JoinTypedDropdownButton`: параметры `Title` (подсказка и имя кнопки для экранного диктора), `AlignRight` и `Split` — как у `JoinDropdownButton`. ([#6592](https://github.com/joinrpg/joinrpg-net/issues/6592))

### Изменено
- `JoinTypedDropdownButton`: `Items` больше не помечен `[EditorRequired]` — `null` означает «загрузка». С `OnClick` до загрузки WebAssembly пункты неактивны, а не теряют нажатие. ([#6592](https://github.com/joinrpg/joinrpg-net/issues/6592))

### Исправлено
- `JoinTypedDropdownButton`: отключённый пункт (`TypedSelectListItem.Disabled`) больше не ссылка `href="#"` — он помечен `aria-disabled="true"`, не фокусируется, не прокручивает страницу наверх и не закрывает меню. Стиль отключённого пункта в `JoinDropdownButton` теперь вешается на `a[aria-disabled="true"]`, а не на класс Bootstrap `li.disabled`. ([#6539](https://github.com/joinrpg/joinrpg-net/issues/6539))
