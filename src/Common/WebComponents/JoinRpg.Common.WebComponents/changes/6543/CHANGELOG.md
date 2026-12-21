### Ломающие изменения
- `JoinButton`: BEM-блок `join-btn` переименован в `join-button` (`join-button--primary`, `join-button--sm` и т. д.), CSS-переменные `--join-btn-*` — в `--join-button-*`. Переход: стили и тесты, опиравшиеся на `join-btn`, перевесьте на `join-button`. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `JoinButton`: каскадный `CascadingEditContext` и обработчик `EditContextValidationStateChanged` больше не публичные. Переход: не требуется — это внутренности кнопки, снаружи их не вызывали. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `DialogButton.Style` и параметр конструктора `style` переименованы в `Variation`/`variation`. Переход: `new DialogButton(..., variation: VariationStyleEnum.Success)`, `button.Variation`. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))

### Добавлено
- `JoinButton.Href` — адрес ссылки по стандарту 9; `JoinButton.Link` устарел и будет удалён в следующем выпуске. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- Переменная палитры `--join-shadow-inset` (тень нажатой кнопки) в `css/variations.css`. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))

### Изменено
- `JoinButton`: основной параметр варианта — `Variation`, устаревшим стал `Style` (будет удалён в следующем выпуске; пока он есть, атрибут `style` на кнопке по-прежнему не работает). ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `JoinButton`: неактивная ссылка (`Href` + `Disabled`) выводится ссылкой без `href` с `aria-disabled="true"` и `tabindex="-1"`, а не кнопкой; у ссылки больше нет атрибута `type`. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `JoinButton`: кнопка с `OnClick` или `AutoConfirm` неактивна, пока нет интерактивного рендера (пререндер до загрузки WebAssembly, статическая страница), — нажатие больше не пропадает молча. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `JoinButton`: прогресс, начатый нажатием, и неактивность по `EnterDisabledState` больше не сбрасываются повторным рендером родителя; `AutoConfirmMessage` по умолчанию следует за текущим `Title`. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `JoinButton`: заглушка кнопки без подписи и иконки — «Кнопка без подписи» вместо `INVALID BUTTON`. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
- `ButtonPreset`: подписи прогресса с многоточием «…», «Создаём…», «ОК» вместо «Ok». ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))

### Исправлено
- `JoinButton`: `class`, переданный атрибутом, дописывается к собственным классам кнопки, а не заменяет их. ([#6543](https://github.com/joinrpg/joinrpg-net/issues/6543))
