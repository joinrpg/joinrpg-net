### Ломающие изменения
- `JoinButton`: прогресс по нажатию (`AutoProgress`) снимается сам, когда `OnClick` завершился — успешно или с исключением; раньше без `args.ExitProgressState = true` кнопка оставалась в прогрессе до перезагрузки страницы. `Submit` и прогресс, который держит родитель через `InProgress`, — как раньше (подробности — README, «Прогресс `JoinButton`»). Переход: если обработчик после успеха уходит со страницы или перезагружает её (`NavigateTo(..., forceLoad: true)`, `Refresh(forceReload: true)`), поставьте на этом пути `args.ExitProgressState = false`, иначе до перехода кнопку можно нажать второй раз; `args.ExitProgressState = true` и `finally { args.ExitProgressState = true; }` можно убрать. ([#6688](https://github.com/joinrpg/joinrpg-net/issues/6688))

### Изменено
- `JoinMoveControl` с `AutoRefresh`: после перемещения кнопка остаётся в прогрессе до перезагрузки страницы. ([#6688](https://github.com/joinrpg/joinrpg-net/issues/6688))

### Исправлено
- `JoinUserLinkEditor`: кнопка «Удалить ссылку» больше не застревает в прогрессе. Раньше после удаления строки её застрявшая кнопка доставалась следующей ссылке, и удалить ту было нельзя до перезагрузки страницы. ([#6688](https://github.com/joinrpg/joinrpg-net/issues/6688))
