### Ломающие изменения
- `JoinSiteBanner`: вместо строки `Text` — разметка `ChildContent`, адреса в тексте сами ссылками больше не становятся. Переход: `<SiteBanner Text="@text" />` → `<JoinSiteBanner>@text</JoinSiteBanner>`, пустой текст проверять снаружи. Забытый `Text` ошибки сборки не даст: он станет HTML-атрибутом, а баннер не появится. ([#6743](https://github.com/joinrpg/joinrpg-net/pull/6743))
### Добавлено
- `JoinSiteBanner`: крестик закрытия — параметр `DismissAction` (адрес, на который уходит POST) и подпись `DismissLabel`. Работает и без JS, запоминает закрытие сервер. ([#6743](https://github.com/joinrpg/joinrpg-net/pull/6743))
