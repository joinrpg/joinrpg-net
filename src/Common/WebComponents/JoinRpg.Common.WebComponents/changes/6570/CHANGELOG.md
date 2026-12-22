### Добавлено
- `JoinFormDialog.AdditionalAttributes`: прочие атрибуты выводятся на `<dialog>`, `class` дописывается к новому собственному классу окна `join-form-dialog` (стандарт 7); ключ с именем параметра `JoinDialog` (`DisableSubmit`, `FooterContent` и т. п.) — `InvalidOperationException`, чтобы не снять блокировку отправки и не подменить кнопки. ([#6570](https://github.com/joinrpg/joinrpg-net/issues/6570))

### Изменено
- `JoinFormDialog.ChildContent` помечен `[EditorRequired]` вместо C#-модификатора `required` (стандарт 8): пропуск содержимого теперь даёт предупреждение в разметке. ([#6570](https://github.com/joinrpg/joinrpg-net/issues/6570))
- `JoinFormDialog`: документация на русском — назначение, режим, параметры, результат `ShowModalAsync`. ([#6570](https://github.com/joinrpg/joinrpg-net/issues/6570))

### Исправлено
- `JoinFormDialog` реализует `IDisposable` и при удалении отписывается от `EditContext.OnFieldChanged` (раньше подписка оставалась). ([#6570](https://github.com/joinrpg/joinrpg-net/issues/6570))
