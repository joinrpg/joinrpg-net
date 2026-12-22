### Ломающие изменения
- `JoinMoveControl` больше не переставляет элементы в переданном списке: `Items` теперь `IReadOnlyList<TItem>`, а новый порядок приходит в новом параметре `ItemsChanged` (`EventCallback<IReadOnlyList<TItem>>`, новый список). `OnMoveCompleted` удалён. Переход: `Items="list" OnMoveCompleted="StateHasChanged"` → `Items="list" ItemsChanged="order => list = order"` (поле — `IReadOnlyList<TItem>`); для `AutoRefresh="true"` ничего менять не нужно. ([#6577](https://github.com/joinrpg/joinrpg-net/issues/6577))
- `JoinMoveControl`: класс подписи в диалоге «Переместить» — `join-move-control__label` вместо `join-move__label`. ([#6577](https://github.com/joinrpg/joinrpg-net/issues/6577))

### Исправлено
- `JoinMoveControl`: если сервер вернул порядок не всех элементов, элементы больше не теряются и не дублируются — отсутствующие в ответе идут в конце в прежнем порядке. ([#6577](https://github.com/joinrpg/joinrpg-net/issues/6577))
- `JoinMoveControl`: подпись «Поместить после» в диалоге связана с полем выбора (`aria-labelledby`) — экранный диктор читает её вместе с полем. ([#6577](https://github.com/joinrpg/joinrpg-net/issues/6577))

### Изменено
- `JoinMoveControl`, `IMoveClient`, `IMoveableListItem`: документация на русском. ([#6577](https://github.com/joinrpg/joinrpg-net/issues/6577))
