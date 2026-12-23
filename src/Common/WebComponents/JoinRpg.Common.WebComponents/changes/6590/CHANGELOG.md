### Ломающие изменения
- `EnumTypedSelector` переименован в `JoinEnumTypedSelector` (стандарт 27). Переход: `<EnumTypedSelector …>` → `<JoinEnumTypedSelector …>`, `EnumTypedSelector<TValue>` → `JoinEnumTypedSelector<TValue>`. ([#6590](https://github.com/joinrpg/joinrpg-net/issues/6590))

### Добавлено
- `JoinEnumTypedSelector.AdditionalAttributes`: прочие атрибуты уходят в `JoinTypedSelector` и выводятся на его корневой `<details>`, `class` и `style` дописываются к собственным. ([#6590](https://github.com/joinrpg/joinrpg-net/issues/6590))
- `JoinEnumTypedSelector.Disabled`: отключает все пункты и не даёт раскрыть список. ([#6590](https://github.com/joinrpg/joinrpg-net/issues/6590))
