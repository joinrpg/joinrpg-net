// Остров FieldNameWarnings следит за серверным полем ввода названия (#6369).
// Сразу сообщает текущее значение — мастер мог начать печатать до старта WASM.
export function subscribe(inputId, dotNetRef) {
  const input = document.getElementById(inputId);
  if (!input) {
    return;
  }
  // Остров мог быть уже уничтожен — тогда подсказки просто не обновляются.
  const report = () => dotNetRef.invokeMethodAsync('OnNameChanged', input.value).catch(() => { });
  input.addEventListener('input', report);
  report();
}
