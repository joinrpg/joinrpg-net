### Ломающие изменения
- `JoinIcon.InputAttributes` (`Dictionary<string, object>`) переименован в `AdditionalAttributes` (`IReadOnlyDictionary<string, object>`). Переход: передавать атрибуты прямо на теге (`<JoinIcon Icon="..." data-x="..." />`) — так работало и раньше; явное присваивание параметра переименовать. ([#6561](https://github.com/joinrpg/joinrpg-net/issues/6561))

### Исправлено
- `JoinIcon`: переданный `class` дописывается к `join-icon`, а не заменяет его, а переданный `style` — к размеру из `Size`. ([#6561](https://github.com/joinrpg/joinrpg-net/issues/6561))
- `JoinIcon` с `Title` больше не скрыт от экранного диктора: это картинка (`role="img"`) с названием из `Title` в `aria-label`. Переданные `aria-label`, `role` и `aria-hidden` главнее вычисленных. Тег-хелпер `<join-icon>` выводит те же атрибуты. ([#6561](https://github.com/joinrpg/joinrpg-net/issues/6561))

### Добавлено
- `JoinIconMarkup.DescribeAccessibility` и `JoinIconAccessibility` — атрибуты доступности иконки, общие для компонента и тег-хелпера. ([#6561](https://github.com/joinrpg/joinrpg-net/issues/6561))
