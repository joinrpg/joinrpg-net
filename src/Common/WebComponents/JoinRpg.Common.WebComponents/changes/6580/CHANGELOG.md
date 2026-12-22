### Ломающие изменения
- `JoinCollapsePanel`: модификатор варианта на корне — `join-panel--*` (как у `JoinPanel`), а не `join-collapse-panel--*`. Переход: свои стили по `.join-collapse-panel--info` и т. п. перепишите на `.join-collapse-panel.join-panel--info`. ([#6580](https://github.com/joinrpg/joinrpg-net/issues/6580))

- `JoinPanel`, `JoinCollapsePanel`: рамка, отступы и цвета панели теперь только в общем CSS пакета `css/join-panel.css` (его подключает `css/join-components.css`), а не в scoped-бандле; без `css/join-components.css` панель остаётся без рамки и отступов. Переход: подключите `css/join-components.css`, как описано в README (раздел «Подключение»). ([#6580](https://github.com/joinrpg/joinrpg-net/issues/6580))

### Добавлено
- `JoinPanel`, `JoinCollapsePanel`, `JoinCollapsePanelGroup`: прочие атрибуты (`AdditionalAttributes`) выводятся на корневой элемент, переданный `class` дописывается к собственным классам. ([#6580](https://github.com/joinrpg/joinrpg-net/issues/6580))
- Переменные палитры `--join-panel-bg`, `--join-panel-shadow`, `--join-panel-footer-bg`, `--join-panel-footer-border` (`css/variations.css`) — фон, тень и подвал панели. ([#6580](https://github.com/joinrpg/joinrpg-net/issues/6580))

### Изменено
- Вид `JoinPanel` и `JoinCollapsePanel` — один общий CSS вместо двух копий scoped CSS. `JoinCollapsePanel` выводит на корне и частях классы `join-panel`, `join-panel__heading`, `join-panel__body` вместе со своими. ([#6580](https://github.com/joinrpg/joinrpg-net/issues/6580))
- `JoinPanel.Body` устарел (`[Obsolete]`), будет удалён в следующем выпуске: тело панели — `ChildContent`. Пока заданы оба, выводится `Body`, как раньше. Замените `<Body>` на `<ChildContent>`. ([#6580](https://github.com/joinrpg/joinrpg-net/issues/6580))
