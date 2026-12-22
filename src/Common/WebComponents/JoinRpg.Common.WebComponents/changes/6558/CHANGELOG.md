### Ломающие изменения
- `HelpLink` переименован в `JoinHelpLink` (стандарт 27), параметр `Message` — в `Label` (стандарт 9). Переход: заменить имя компонента и параметра в разметке. ([#6558](https://github.com/joinrpg/joinrpg-net/issues/6558))

### Добавлено
- `JoinHelpLink`: параметр `AdditionalAttributes` — прочие атрибуты выводятся на ссылку, `class` дописывается к `join-help-link`. ([#6558](https://github.com/joinrpg/joinrpg-net/issues/6558))

### Исправлено
- `JoinHelpLink`: у ссылки из одной иконки (без `Label`) появилось имя для экранного диктора — `aria-label` из `Title`, а без него «Справка». ([#6558](https://github.com/joinrpg/joinrpg-net/issues/6558))
