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
