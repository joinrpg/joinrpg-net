### Ломающие изменения
- `JoinAvatar`: параметр `Size` (размер в пикселях) переименован в `SizePx` — `Size` по словарю параметров зарезервирован за `SizeStyleEnum?`. Переход: `<JoinAvatar Size="64" />` → `<JoinAvatar SizePx="64" />`, в `<component>` — `param-SizePx`. ([#6559](https://github.com/joinrpg/joinrpg-net/issues/6559))

### Добавлено
- `JoinAvatar`: параметр `Alt` (по умолчанию `alt=""` — аватар декоративный) и `AdditionalAttributes` — прочие атрибуты уходят на `<img>`, `class` дописывается к `join-avatar`. ([#6559](https://github.com/joinrpg/joinrpg-net/issues/6559))

### Изменено
- `JoinAvatar`: у `<img>` класс `join-avatar`, рамка — в scoped CSS вместо inline `style`, цвет рамки — переменная `--join-avatar-border` в `css/variations.css` (рамка теперь требует подключённого `join-components.css`). Относительный `Uri` больше не падает, а выводится как есть. ([#6559](https://github.com/joinrpg/joinrpg-net/issues/6559))
