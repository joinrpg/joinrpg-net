### Ломающие изменения
- `JoinIconButton.Link` переименован в `Href`. Переход: `<JoinIconButton Preset="ButtonPreset.Edit" Href="..." />`. ([#6545](https://github.com/joinrpg/joinrpg-net/issues/6545))
- `JoinIconButton` без подсказки — `Title` не задан, а у пресета нет подписи (`ButtonPreset.None`, `Up`, `Down`) — бросает `InvalidOperationException`: у ссылки из одной иконки иначе нет имени для экранного диктора. Это касается и `JoinContactLink` с `Collapse="true"` без `Title`. Переход: задать `Title`. ([#6545](https://github.com/joinrpg/joinrpg-net/issues/6545))
### Добавлено
- `JoinIconButton`: параметр `AdditionalAttributes` — атрибуты (`target`, `rel`, `id`, `data-*`) выводятся на `<a>`, `class` дописывается к `join-icon-button`. ([#6545](https://github.com/joinrpg/joinrpg-net/issues/6545))
