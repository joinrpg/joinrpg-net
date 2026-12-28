export function showModal(dialog) {
  try {
    dialog.showModal();
  } catch (e) {
    console.error('Ошибка при открытии:', e);
  }
}

export function closeModal(dialog) {
  dialog.close();
}

// Поле с ошибкой может быть прокручено за край окна — без фокуса клик по «Сохранить» выглядел бы как «ничего не произошло».
export function focusFirstInvalid(dialog) {
  const invalid = dialog.querySelector('[aria-invalid="true"]');
  if (!invalid) {
    return;
  }
  // У свёрнутого списка (details) aria-invalid стоит внутри скрытой панели — фокус на его кнопку.
  // У группы радиокнопок — на обёртке, фокус на первый контрол.
  const details = invalid.closest('details');
  const target = (dialog.contains(details) ? details.querySelector('summary') : null)
    ?? (invalid.matches('input, select, textarea') ? invalid : invalid.querySelector('input, select, textarea'))
    ?? invalid;
  target.focus();
}

// Непонятный браузеру ввод («20 шт» в числовом поле) отдаётся коду пустой строкой — без проверки он сохранился бы
// как «не указано». reportValidity ставит фокус на поле и показывает сообщение браузера.
export function reportBadInput(dialog) {
  const bad = [...dialog.querySelectorAll('input')].find(input => input.validity.badInput);
  bad?.reportValidity();
  return bad !== undefined;
}

// Вставка списка столбиком в JoinUserLinkEditor. Строка редактора — однострочное поле, и браузер склеил бы строки
// («1» и «42» стали бы «142»), поэтому раскладываем их сами. handler — UserLinkPasteHandler на стороне C#.
export function handleListPaste(root, handler, maxLength) {
  root.addEventListener('paste', async event => {
    const input = event.target;
    const row = input instanceof HTMLInputElement ? input.closest('.join-user-link-editor__row') : null;
    if (!row || input.readOnly || input.disabled) {
      return;
    }

    const text = event.clipboardData?.getData('text') ?? '';
    // Выделенное заменяется, а остаток строки не склеивается со вставленным.
    const before = input.value.slice(0, input.selectionStart);
    const after = input.value.slice(input.selectionEnd);
    // Предел действует и на одну строку: введённый текст тоже уходит на сервер одним сообщением.
    if (before.length + text.length + after.length > maxLength) {
      event.preventDefault();
      await handler.invokeMethodAsync('RejectPaste');
      return;
    }

    const lines = splitLines(text);
    if (lines.length < 2) {
      return; // Одну строку браузер вставит сам.
    }
    event.preventDefault();

    const index = [...root.querySelectorAll('.join-user-link-editor__row')].indexOf(row);
    await handler.invokeMethodAsync('PasteRows', index, [...splitLines(before), ...lines, ...splitLines(after)]);
    [...root.querySelectorAll('.join-user-link-editor__row input')].at(-1)?.focus();
  });
}

function splitLines(text) {
  return text.split(/[\r\n]+/).map(line => line.trim()).filter(line => line !== '');
}
