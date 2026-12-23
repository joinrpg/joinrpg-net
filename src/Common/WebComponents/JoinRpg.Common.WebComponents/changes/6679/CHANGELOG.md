### Добавлено
- `JoinTypedSelector<TKey, TItem>`, `JoinEnumTypedSelector<TValue>`, `JoinTimeZoneSelector`: обязательный выбор (`Required` или `[Required]` на привязке) описывает кнопку списка скрытым текстом «Обязательное поле» (`aria-describedby`) — диктор сообщает обязательность, пока панель свёрнута, и у множественного выбора, где у группы галочек нет `aria-required` (стандарт 16). Текст описания у `JoinTypedSelector` меняется параметром `RequiredDescription`. ([#6679](https://github.com/joinrpg/joinrpg-net/issues/6679))

### Изменено
- `JoinTypedSelector<TKey, TItem>` (и через него `JoinEnumTypedSelector<TValue>`, `JoinTimeZoneSelector`): радиокнопки и галочки пунктов получили класс `join-typed-selector__input`, scoped CSS опирается на него, а не на тег (стандарт 3). ([#6679](https://github.com/joinrpg/joinrpg-net/issues/6679))
