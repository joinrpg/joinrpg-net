### Добавлено
- Опциональный базовый слой для сайта без Bootstrap: `css/join-reset.css` (modern-normalize 3.0.1) и `css/join-base.css` (метрики страницы как в Bootstrap 3.4.0: шрифт Roboto 14px / 1.42857, заголовки, абзацы, списки, ссылки, `label`, `code`, рамка `:focus-visible`). Оба в каскадных слоях `@layer reset, base` — CSS пакета и сайта их перебивает. Подключение — README, раздел «Стили». ([#6736](https://github.com/joinrpg/joinrpg-net/issues/6736))

### Изменено
- `JoinFormRow` и `JoinFormRowFor` не выходят за родителя: вместо отрицательных полей ±15px (как `.form-horizontal .form-group` в Bootstrap 3) ширина колонок пересчитана так, что подпись и поле стоят на прежних местах. Без `.container` строка больше не уезжает влево. ([#6736](https://github.com/joinrpg/joinrpg-net/issues/6736))
- `JoinAvatar` остаётся квадратным, даже если CSS сайта задаёт `img { height: auto }` (так делает `css/join-base.css`). ([#6736](https://github.com/joinrpg/joinrpg-net/issues/6736))
