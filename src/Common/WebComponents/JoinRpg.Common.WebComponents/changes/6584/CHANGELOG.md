### Ломающие изменения
- `SiteBanner` переименован в `JoinSiteBanner`, корневой класс `site-banner` → `join-site-banner`. Переход: поменять имя тега (и селектор в CSS, если на него опирались) и перенести текст из `Text` в содержимое, см. [#6743](https://github.com/joinrpg/joinrpg-net/pull/6743). ([#6584](https://github.com/joinrpg/joinrpg-net/issues/6584))
### Добавлено
- `JoinSiteBanner`: параметр `AdditionalAttributes` — атрибуты выводятся на корневой элемент, `class` дописывается. ([#6584](https://github.com/joinrpg/joinrpg-net/issues/6584))
