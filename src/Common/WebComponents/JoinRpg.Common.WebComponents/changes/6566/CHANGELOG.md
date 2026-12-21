### Ломающие изменения
- `UserLink`: убрано публичное свойство `ProfileUri` (в режиме `ViewMode.Hide` локатор хоста на нём бросал исключение). Переход: адрес профиля берите у `IUriLocator<UserLinkViewModel>` напрямую. ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))
- `UserLinkViewModel.Hidden` и `UserLinkViewModel.Deleted` — `static readonly`: присвоить им другое значение больше нельзя. Переход: не требуется, если поля только читаются. ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))
- Классы ссылки на пользователя `join-user` / `join-user--private` переименованы в `join-user-link` / `join-user-link--private` (стандарт 2). Переход: перевесьте стили и тесты хоста на новые классы. ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))

### Добавлено
- `JoinUserLink` — новое имя `UserLink` (стандарт 27); параметры те же, плюс `HiddenLabel` — текст вместо имени в режиме `ViewMode.Hide` (по умолчанию «скрыто») и `AdditionalAttributes` — прочие атрибуты корневого элемента, переданный `class` дописывается к классам компонента. ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))
- Переменная палитры `--join-hidden-object-bg` — подсветка объектов, скрытых от игроков (`css/variations.css`). Подсветка `JoinUserLink` в режиме `ShowAsPrivate` берёт цвет из неё, так что нужен подключённый `css/join-components.css`. ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))

### Изменено
- `UserLink` устарел: это наследник `JoinUserLink` с `[Obsolete]`, удаляется в следующем выпуске. Замените `<UserLink` на `<JoinUserLink`. ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))
- `JoinUserLink`: в режимах `Hide` и `Deleted` у компонента есть корневой `<span class="join-user-link join-user-link--hidden|--deleted">` (раньше — иконка и `<i>` без обёртки); имя не переносится посреди строки (`white-space: nowrap`, раньше — только в стилях портала). ([#6566](https://github.com/joinrpg/joinrpg-net/issues/6566))

### Исправлено
- `JoinUserLink` (`UserLink`) в режиме `ViewMode.Hide` писал «занято» везде, а не только в сетке ролей; теперь по умолчанию — «скрыто», текст задаётся `HiddenLabel`. ([#6540](https://github.com/joinrpg/joinrpg-net/issues/6540))
