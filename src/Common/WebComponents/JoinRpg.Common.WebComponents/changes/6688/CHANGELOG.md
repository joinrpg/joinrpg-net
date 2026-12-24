### Ломающие изменения
- `JoinButton`: прогресс, в который кнопка переходит по нажатию (`AutoProgress`), теперь снимается сам, когда `OnClick` завершился: успешно, с исключением (оно пробрасывается дальше) или без `ButtonClickEventArgs` в сигнатуре. Раньше прогресс снимался только по `args.ExitProgressState = true`, иначе кнопка оставалась занятой до перезагрузки страницы. Кнопка `Submit` и кнопка, которую родитель держит в прогрессе через `InProgress`, по-прежнему не снимают прогресс после `OnClick`. Переход: если обработчик после успеха уходит со страницы или перезагружает её (`NavigationManager.NavigateTo(..., forceLoad: true)`, `NavigationManager.Refresh(forceReload: true)`), поставьте на этом пути `args.ExitProgressState = false`, иначе до перехода кнопку можно нажать второй раз; `args.ExitProgressState = true` и `try { ... } finally { args.ExitProgressState = true; }` больше не нужны, их можно убрать. ([#6688](https://github.com/joinrpg/joinrpg-net/issues/6688))

### Изменено
- `JoinMoveControl` с `AutoRefresh`: после перемещения кнопка остаётся в прогрессе до перезагрузки страницы. ([#6688](https://github.com/joinrpg/joinrpg-net/issues/6688))

### Исправлено
- `JoinUserLinkEditor`: кнопка «Удалить ссылку» больше не застревает в прогрессе. Раньше после удаления строки её застрявшая кнопка доставалась следующей ссылке, и удалить ту было нельзя до перезагрузки страницы. ([#6688](https://github.com/joinrpg/joinrpg-net/issues/6688))
