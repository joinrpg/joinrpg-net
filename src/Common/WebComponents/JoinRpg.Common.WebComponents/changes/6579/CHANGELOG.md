### Ломающие изменения
- `JoinTable`: класс прокручиваемой обёртки `join-table-responsive` переименован в `join-table__scroll` (стандарт 2). Переход: перевесьте стили и тесты хоста на новый класс. ([#6579](https://github.com/joinrpg/joinrpg-net/issues/6579))
- `JoinTable`, `JoinItemsTable<TItem>`: цвета рамки и подсветки строки берутся из палитры (`--join-table-border`, `--join-table-row-hover-bg` в `css/variations.css`, стандарт 4); без подключённого `css/join-components.css` таблица остаётся без рамок и подсветки. Переход: подключите `_content/JoinRpg.Common.WebComponents/css/join-components.css` в layout (см. README). ([#6579](https://github.com/joinrpg/joinrpg-net/issues/6579))

### Добавлено
- `JoinTable` и `JoinItemsTable<TItem>`: параметр `AdditionalAttributes` — прочие атрибуты выводятся на `<table>` (не на обёртку прокрутки), переданный `class` дописывается к классам таблицы. ([#6579](https://github.com/joinrpg/joinrpg-net/issues/6579))
- `JoinTable`: защищённое виртуальное свойство `BodyContent` — точка расширения для наследника, который строит тело таблицы сам. ([#6579](https://github.com/joinrpg/joinrpg-net/issues/6579))
- Переменные палитры `--join-table-border` и `--join-table-row-hover-bg` (`css/variations.css`). ([#6579](https://github.com/joinrpg/joinrpg-net/issues/6579))

### Изменено
- `JoinItemsTable<TItem>` больше не записывает своё тело в унаследованный параметр `TableBody`: тело строится из `Items` через `BodyContent`, `TableBody` по-прежнему задавать нельзя. ([#6579](https://github.com/joinrpg/joinrpg-net/issues/6579))
