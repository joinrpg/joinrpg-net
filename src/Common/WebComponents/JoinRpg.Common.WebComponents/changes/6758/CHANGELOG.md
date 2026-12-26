### Изменено
- `JoinButton`, `JoinDropdownButton`, `JoinDotsMenu`, `JoinTypedDropdownButton`, `JoinButtonGroup`: соседние кнопки пакета вне `JoinButtonGroup` теперь всегда разделены отступом 0.5em — в любом контейнере, в том числе кнопка с подсказкой (`Title`) и с подтверждением (`AutoConfirm`). Внутри группы кнопки по-прежнему склеены. Там, где в разметке между кнопками был пробел, зазор растёт примерно с 4 до 11px. Собственные `gap`, `margin`, `&nbsp;` и разделители вроде « | » между кнопками нужно убрать, иначе зазор удвоится. ([#6758](https://github.com/joinrpg/joinrpg-net/pull/6758))
- `JoinMoveControl`: с `SkipGroup` вне чужой `JoinButtonGroup` кнопки «вверх» и «вниз» теперь раздвигаются. `SkipGroup` — только внутри чужой группы. ([#6758](https://github.com/joinrpg/joinrpg-net/pull/6758))
- `JoinItemListPanel`: в действиях заголовка (`HeaderActions`) и строки (`ItemActions`) зазор между кнопками даёт общее правило; свой зазор остался только между строками при переносе. ([#6758](https://github.com/joinrpg/joinrpg-net/pull/6758))

### Исправлено
- Кнопки подряд больше не слипаются, если Blazor вырезал пробел между ними (вторая выводится под `@if`). ([#6758](https://github.com/joinrpg/joinrpg-net/pull/6758))
- `JoinFormRow`, `JoinEditForm`: у `JoinAlert` сразу под кнопками появился отступ сверху. ([#6758](https://github.com/joinrpg/joinrpg-net/pull/6758))
