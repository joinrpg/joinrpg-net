### Ломающие изменения
- `FormRow` переименован в `JoinFormRow`, `FormRowFor` — в `JoinFormRowFor` (стандарт 27), без устаревших наследников. Переход: поменять имена тегов `<FormRow>` → `<JoinFormRow>`, `<FormRowFor>` → `<JoinFormRowFor>`. Корневой класс `join-form-row` не изменился. ([#6571](https://github.com/joinrpg/joinrpg-net/issues/6571))
- `JoinFormRow`, `JoinFormRowFor`: параметр прочих атрибутов `InputAttributes` (`Dictionary<string, object>`) заменён на `AdditionalAttributes` (`IReadOnlyDictionary<string, object>?`, стандарт 7). Переход: атрибуты в разметке менять не нужно; если строке передавали словарь явно (`InputAttributes="@dict"`), передайте его через `@attributes` или `AdditionalAttributes`. ([#6571](https://github.com/joinrpg/joinrpg-net/issues/6571))
- `JoinFormRow`: удалён параметр `DescriptionFragment` — пояснение задаётся одним параметром `Description` (стандарт 10); раньше при заданных обоих разметка молча выбрасывалась. Переход: пояснение с разметкой положите в конец `ChildContent` через `<JoinDescription>…</JoinDescription>` — выглядит так же. ([#6571](https://github.com/joinrpg/joinrpg-net/issues/6571))

### Изменено
- `JoinFormRowFor`: параметр `For` помечен `[EditorRequired]`. ([#6571](https://github.com/joinrpg/joinrpg-net/issues/6571))

### Исправлено
- `JoinFormRow`, `JoinFormRowFor`: переданный `class` дописывается к `join-form-row`, а не заменяет его — строка больше не теряет раскладку и отступы. ([#6571](https://github.com/joinrpg/joinrpg-net/issues/6571))
- `JoinFormRow`, `JoinFormRowFor`: пустое пояснение (`Description=""` или `[Display(Description = "")]`) больше не выводит пустой `JoinDescription`. ([#6571](https://github.com/joinrpg/joinrpg-net/issues/6571))
