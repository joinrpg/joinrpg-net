### Ломающие изменения
- `JoinPager`: новый обязательный параметр `PageHref` — адрес страницы по номеру. Ссылки переключателя ведут на настоящие адреса и работают без Blazor-рантайма: на статической странице и в острове до загрузки WebAssembly (раньше `href=""` уводил на корень сайта). Компонент стал гибридным (`[RenderCategory(RenderCategory.Hybrid)]` вместо `Interactive`). `PageChanged` больше не обязателен: если задан, в интерактивном режиме нажатие вызывает его вместо перехода. Переход: передайте `PageHref`, например `PageHref="@(p => $"?page={p}")"`. ([#6578](https://github.com/joinrpg/joinrpg-net/issues/6578))
- `JoinPager`: класс `join-pager` перенесён с `<ul>` на корневой `<nav>`, у списка теперь `join-pager__list`. Переход: свои стили по `ul.join-pager` перевесьте на `.join-pager__list`. ([#6578](https://github.com/joinrpg/joinrpg-net/issues/6578))

### Добавлено
- `JoinPager`: `AdditionalAttributes` выводятся на `<nav>`, `class` дописывается к собственному; так же переопределяется `aria-label` — например, когда переключателей на странице два. ([#6578](https://github.com/joinrpg/joinrpg-net/issues/6578))
- Переменные палитры `--join-link-color`, `--join-link-hover-color`, `--join-border-subtle`, `--join-hover-bg` (`css/variations.css`). ([#6578](https://github.com/joinrpg/joinrpg-net/issues/6578))

### Изменено
- `JoinPager`: цвета — из палитры пакета, вид не изменился; у ссылок больше нет атрибута `title` (имя для экранного диктора по-прежнему в `aria-label`). ([#6578](https://github.com/joinrpg/joinrpg-net/issues/6578))
