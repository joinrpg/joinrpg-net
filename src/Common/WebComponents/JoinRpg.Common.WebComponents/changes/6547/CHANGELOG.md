### Ломающие изменения
- `AutoConfirmDialog` и `JoinMessageIcon` убраны из публичного API (стандарт 27). `AutoConfirmDialog` был обёрткой для `AutoConfirm` у `JoinButton` и `JoinTypedDropdownButton`, `JoinMessageIcon` — частью `JoinMessageDialog`. Переход: вместо `AutoConfirmDialog` — `JoinMessageDialog` с `Type="MessageDialogType.Confirmation"` (у `AutoConfirmDialog` это был вид по умолчанию, у `JoinMessageDialog` — `None`), `Buttons="@DialogButtons.ConfirmCancel(кнопка подтверждения)"`, вместо `ConfirmAsync` — `ShowBoolModalAsync`. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))
- `JoinMessageDialog`: классы переведены на BEM (стандарт 2) — `join-dialog-message` → `join-message-dialog__body`, `join-dialog-message-icon` → `join-message-dialog__icon`, `join-dialog-message-content` → `join-message-dialog__content`; иконка теперь не вложенный `<span class="join-message-icon">`, а сам `join-message-dialog__icon`, модификаторы цвета `join-message-icon--info`/`--success`/`--warning`/`--danger` → `join-message-dialog__icon--info` и т. д. У окна — класс `join-message-dialog`. Переход: перевесьте свои стили на новые классы. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))

### Добавлено
- `JoinMessageDialog.Variation` — цвет иконки (стандарт 11); по умолчанию — по виду сообщения `Type`, как раньше. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))
- `JoinMessageDialog.AdditionalAttributes`: прочие атрибуты выводятся на `<dialog>`, `class` дописывается к `join-message-dialog`; ключ с именем параметра `JoinDialog` (`ShowCloseButton`, `FooterContent` и т. п.) — `InvalidOperationException`, чтобы не подменить заголовок и кнопки окна. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))
- `DialogButtons.ConfirmCancel(confirm)` — кнопка подтверждения и «Отменить» (кнопка отмены) для окна подтверждения, как у `AutoConfirm`. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))
- `JoinMessageDialog.IconLabel` — название иконки для экранного диктора вместо названия по умолчанию. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))

### Изменено
- `JoinMessageDialog`: окно больше не занимает половину экрана по ширине и не ограничено 40% по высоте (раньше — постоянные inline-стили `max-width: 50%; max-height: 40%`). Ширина подстраивается под текст, но не больше `40em` (на узком экране — по ширине экрана), длинный текст прокручивается внутри окна (не выше `60vh`). ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))
- `JoinMessageDialog`, `MessageDialogType`: документация на русском. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))

### Исправлено
- `JoinMessageDialog`: у иконки есть название для экранного диктора (`role="img"`, `aria-label` «Вопрос», «Информация», «Успех», «Внимание», «Ошибка») — раньше вид сообщения передавался только цветом и картинкой. ([#6547](https://github.com/joinrpg/joinrpg-net/issues/6547))
