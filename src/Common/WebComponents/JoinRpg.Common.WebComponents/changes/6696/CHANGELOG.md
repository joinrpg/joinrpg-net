### Ломающие изменения
- `JoinEditForm` (интерактивная): кнопка `JoinButton Submit` держит прогресс до конца `OnValidSubmit`/`OnSubmit` (раньше снимала на успешной валидации), повторная отправка до этого игнорируется; голый `EditForm` и `Static` — без изменений. Переход: на пути с уходом со страницы (`NavigateTo(..., forceLoad: true)`, `Refresh(forceReload: true)`) вызовите `editContext.KeepSubmitProgress()`, ручной прогресс (`AutoProgress="false"` + `InProgress`) можно убрать. ([#6696](https://github.com/joinrpg/joinrpg-net/issues/6696))

### Добавлено
- `EditContextSubmitProgressExtensions.KeepSubmitProgress()` — оставить кнопку `Submit` в прогрессе после обработчика отправки `JoinEditForm`. ([#6696](https://github.com/joinrpg/joinrpg-net/issues/6696))
