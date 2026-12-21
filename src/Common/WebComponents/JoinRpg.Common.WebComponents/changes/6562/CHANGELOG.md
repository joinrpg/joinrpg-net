### Ломающие изменения
- `PriceElement` переименован в `JoinPrice` без старого имени (стандарт 27). Корень — `<span class="join-price">` вместо классов портала `price-value price-RUR`; знак рубля — текст в разметке (`<span class="join-price__currency">₽</span>`), а не CSS-псевдоэлемент, поэтому копируется вместе с суммой и читается экранным диктором. Переход: `<PriceElement Price="…" />` → `<JoinPrice Price="…" />`; стили и тесты, опиравшиеся на `.price-value`, — на `.join-price`; текст элемента теперь включает « ₽». ([#6562](https://github.com/joinrpg/joinrpg-net/issues/6562))

### Добавлено
- `JoinPrice` принимает прочие атрибуты (`AdditionalAttributes`, например `id`) и выводит их на корневой элемент; `class` дописывается к собственному. ([#6562](https://github.com/joinrpg/joinrpg-net/issues/6562))
