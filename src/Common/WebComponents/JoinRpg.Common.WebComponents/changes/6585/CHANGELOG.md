### Добавлено
- `JoinSupportInfoPanel`: прочие атрибуты (`AdditionalAttributes`) выводятся на корень панели, переданный `class` дописывается к собственным классам. ([#6585](https://github.com/joinrpg/joinrpg-net/issues/6585))

### Изменено
- `SupportInfoPanel` переименован в `JoinSupportInfoPanel`; старое имя — устаревший (`[Obsolete]`) наследник с теми же параметрами, будет удалён в следующем выпуске. Переход: поменять имя тега. ([#6585](https://github.com/joinrpg/joinrpg-net/issues/6585))
- `JoinSupportInfoPanel`: `RequestId`, `PodName`, `Version` — без C#-модификатора `required`, обязательность проверяется `[EditorRequired]` в разметке. ([#6585](https://github.com/joinrpg/joinrpg-net/issues/6585))
