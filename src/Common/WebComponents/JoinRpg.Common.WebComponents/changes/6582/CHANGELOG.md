### Ломающие изменения
- Удалён `JoinTestComponent` — отладочная витрина кнопок и диалогов, её заменил каталог компонентов (components.joinrpg.ru). Переход: не требуется, вне joinrpg не использовался. ([#6582](https://github.com/joinrpg/joinrpg-net/issues/6582))
- Удалён устаревший `JoinMoveControlNonInteractive` (и пространство имён `JoinRpg.Common.WebComponents.ElementMoving`). Переход: `JoinMoveControl` + `IMoveClient`. ([#6582](https://github.com/joinrpg/joinrpg-net/issues/6582))
