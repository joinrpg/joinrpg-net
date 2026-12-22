### Ломающие изменения
- `JoinEditForm.AdditionalAttributes` — `IReadOnlyDictionary<string, object>?` вместо `Dictionary<string, object>?` (стандарт 7). Переход: атрибуты, переданные в разметке, менять не нужно; код, который читает или присваивает свойство из C#, переводится на `IReadOnlyDictionary`. ([#6569](https://github.com/joinrpg/joinrpg-net/issues/6569))

### Добавлено
- `JoinEditForm.PrerenderDisabled`: до загрузки WebAssembly пререндеренная форма видна сразу, но заблокирована `<fieldset disabled>`, вместо заглушки загрузки. ([#6528](https://github.com/joinrpg/joinrpg-net/issues/6528))

### Изменено
- `JoinEditForm`: документация параметров на русском, режим рендеринга — гибридный; смена `FormName` меняет префикс имён у уже отрисованных полей. ([#6569](https://github.com/joinrpg/joinrpg-net/issues/6569))
- Клик по подписи `JoinFormRow` не открывает список `TypedSelector` внутри отключённого `<fieldset>`. ([#6528](https://github.com/joinrpg/joinrpg-net/issues/6528))

### Исправлено
- `JoinEditForm` с `Model=` и `OnInvalidSubmit` (или другим колбэком, после которого перерисовывается родитель) показывает сообщения валидации: форма больше не пересоздаёт `EditContext` на каждом рендере. ([#6397](https://github.com/joinrpg/joinrpg-net/issues/6397))
