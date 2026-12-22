### Ломающие изменения
- `PrintableBadge` переименован в `JoinPrintableBadge`; он и `PrintableBadgeLine` перенесены из `JoinRpg.Common.WebComponents.Badges` в `JoinRpg.Common.WebComponents`. Переход: поменять имя тега и убрать `@using JoinRpg.Common.WebComponents.Badges`. Категория режима — `[RenderCategory(RenderCategory.Hybrid)]`: в интерактивном режиме скрипт подгонки шрифта компонент грузит сам, статическая страница подключает его тегом. ([#6581](https://github.com/joinrpg/joinrpg-net/issues/6581))
- `JoinPrintableBadge`: классы по BEM — `join-printable-badge__background`, `join-printable-badge__line`, `join-printable-badge__line--wrap` вместо `join-printable-badge-background`, `join-printable-badge-line`, `join-printable-badge-wrap`. Переход: поправить свои селекторы. ([#6581](https://github.com/joinrpg/joinrpg-net/issues/6581))
### Добавлено
- `JoinPrintableBadge`: параметр `AdditionalAttributes` — атрибуты выводятся на корень бейджа, `class` и `style` дописываются. ([#6581](https://github.com/joinrpg/joinrpg-net/issues/6581))
- Переменные `--join-print-color`, `--join-print-bg` в `css/variations.css` — цвета текста и фона бейджа. ([#6581](https://github.com/joinrpg/joinrpg-net/issues/6581))
### Исправлено
- `JoinPrintableBadge` в интерактивном режиме грузит скрипт подгонки шрифта от базового адреса сайта (`<base href>`, `NavigationManager.BaseUri`), а не от корня домена — работает при `PathBase`, если хост выставляет `<base href>` с его учётом. ([#6581](https://github.com/joinrpg/joinrpg-net/issues/6581))
