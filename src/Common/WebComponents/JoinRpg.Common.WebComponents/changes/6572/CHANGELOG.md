### Ломающие изменения
- `JoinTextArea`: классы по BEM — обёртка `join-text-area` (с кнопкой копирования — ещё `join-text-area--copyable`), счётчик длины `join-text-area__counter` вместо `join-textarea-counter`, кнопка копирования `join-text-area__copy-button`; счётчик теперь внутри обёртки. Кнопка копирования — с `aria-label` и подсказкой `Tooltip` вместо атрибута `title`. Переход: стили и тесты по `.join-textarea-counter` перевесьте на `.join-text-area__counter`; кнопку копирования ищите по `aria-label`, а не по `title`. ([#6572](https://github.com/joinrpg/joinrpg-net/issues/6572))

### Добавлено
- `JoinTextArea`, `JoinMarkdownTextArea`: параметр `Name` — явное имя поля, побеждает имя из `ValueExpression`; `CopyButtonLabel` — подсказка кнопки копирования (по умолчанию «Скопировать»). ([#6572](https://github.com/joinrpg/joinrpg-net/issues/6572))
- `JoinMarkdownTextArea`: пробрасывает в поле `ReadOnly` и `HasCopyButton`; подсказку о Markdown можно заменить (`HintContent`) или скрыть (`ShowHint="false"`). ([#6572](https://github.com/joinrpg/joinrpg-net/issues/6572))
- `variations.css`: переменная приглушённого текста `--join-text-muted` (как `.text-muted` в Bootstrap 3). ([#6572](https://github.com/joinrpg/joinrpg-net/issues/6572))

### Исправлено
- `JoinTextArea`, `JoinMarkdownTextArea`: изменение `Value` снаружи (очистка после отправки, подстановка шаблона) отражается в поле и в счётчике длины; раньше поле показывало прежний текст. Перерисовка родителя с прежним `Value` набранный текст не стирает. ([#6538](https://github.com/joinrpg/joinrpg-net/issues/6538))
- `JoinMarkdownTextArea`: ссылка подсказки о Markdown, открывающаяся в новой вкладке, — с `rel="noopener"`. ([#6572](https://github.com/joinrpg/joinrpg-net/issues/6572))
