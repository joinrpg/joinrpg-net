### Изменено
- `JoinTextArea`, `JoinMarkdownTextArea`: поле растёт по высоте вместе с текстом (CSS `field-sizing: content`), до 75% высоты окна, дальше — прокрутка; `Rows` теперь задаёт минимальную высоту. В браузерах без поддержки `field-sizing` поле, как раньше, высотой `Rows` строк. ([#4203](https://github.com/joinrpg/joinrpg-net/issues/4203))
