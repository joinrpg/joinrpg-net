### Изменено
- `JoinCheckbox` обходится без Bootstrap 3: свои отступы, как у BS3 (`margin: 4px 0 0` — без Bootstrap пропали нативные отступы браузера, в том числе справа), и курсор «нельзя» у неактивной галочки. ([#6723](https://github.com/joinrpg/joinrpg-net/issues/6723))

### Исправлено
- Вид компонентов не зависит от Bootstrap 3: `JoinAvatar` выровнен по середине строки, кнопка копирования `JoinTextArea` и крестик `JoinDialog` наследуют шрифт страницы, зазор `JoinDialog` до краёв окна — 20px независимо от корневого шрифта. ([#6723](https://github.com/joinrpg/joinrpg-net/issues/6723))
