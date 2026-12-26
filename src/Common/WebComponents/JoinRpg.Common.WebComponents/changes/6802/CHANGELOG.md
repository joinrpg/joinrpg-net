### Изменено
- `css/join-base.css` ближе к Bootstrap 3.4.0: кнопки и поля наследуют шрифт, высоту строки и цвет текста (у галочки и радиокнопки — `line-height: normal`), у кнопок курсор-рука, у неактивных кнопок и полей обычный, у неактивных галочки и радиокнопки — «нельзя»; `b`, `strong` — 700, `small` — 85%, `code`, `kbd`, `pre`, `samp` — моноширинный стек Bootstrap. Неактивная кнопка, в отличие от Bootstrap, остаётся браузерно-серой. ([#6802](https://github.com/joinrpg/joinrpg-net/pull/6802))

### Исправлено
- `JoinTextArea`: кнопка копирования и её иконка — цвета текста страницы, а не чёрные, и без Bootstrap. ([#6802](https://github.com/joinrpg/joinrpg-net/pull/6802))
- `JoinIcon` не сжимается, если CSS сайта задаёт `svg { max-width: 100% }` (так делает `css/join-base.css`): в кнопке `JoinUserLinkEditor` иконка была уже 12px. ([#6802](https://github.com/joinrpg/joinrpg-net/pull/6802))
