### Ломающие изменения
- `VersionPanel` переименован в `JoinVersionPanel` (стандарт 27). Переход: замените `VersionPanel` на `JoinVersionPanel`; вне joinrpg компонент не использовался. ([#6586](https://github.com/joinrpg/joinrpg-net/issues/6586))

### Добавлено
- `JoinVersionPanel`: прочие атрибуты (`AdditionalAttributes`) выводятся на корень панели, переданный `class` дописывается к собственным классам. ([#6586](https://github.com/joinrpg/joinrpg-net/issues/6586))

### Изменено
- `JoinVersionPanel.Version`: обязательность — через `[EditorRequired]`, а не C#-модификатор `required`. ([#6586](https://github.com/joinrpg/joinrpg-net/issues/6586))

### Исправлено
- `JoinVersionPanel`: ссылка на коммит, открывающаяся в новой вкладке, получила `rel="noopener"`. ([#6586](https://github.com/joinrpg/joinrpg-net/issues/6586))
