### Ломающие изменения
- `JoinIconMarkup`: поле `SpriteUrl` убрано, у `Describe` и `BuildHtml` появился обязательный вторым параметр `basePath` — путь сайта от корня домена (`PathBase`). Переход: вместо `SpriteUrl` — `JoinIconMarkup.BuildSpriteUrl(basePath)`; в тег-хелпере передавайте `HttpRequest.PathBase.ToUriComponent()`, в Blazor — `new Uri(NavigationManager.BaseUri).AbsolutePath`; для сайта в корне домена — `"/"`. ([#5974](https://github.com/joinrpg/joinrpg-net/issues/5974))
- `JoinIcon` получает `NavigationManager` из DI. Переход: при рендере без хоста Blazor (свой `HtmlRenderer`) нужен инициализированный `NavigationManager` — зарегистрируйте свой или, если он уже зарегистрирован `AddRazorComponents()`, но рендер идёт вне эндпойнта, инициализируйте его (иначе `BaseUri` бросит `InvalidOperationException` при отрисовке); в bUnit, SSR и WebAssembly он уже готов. ([#5974](https://github.com/joinrpg/joinrpg-net/issues/5974))

### Добавлено
- `JoinIconMarkup.BuildSpriteUrl(basePath)` — адрес спрайта иконок для сайта с заданным базовым путём. ([#5974](https://github.com/joinrpg/joinrpg-net/issues/5974))

### Исправлено
- Иконки (`JoinIcon` и разметка `JoinIconMarkup`) грузят спрайт от базового адреса сайта (`NavigationManager.BaseUri`, `PathBase`), а не от корня домена — работают у сайта в подкаталоге. Теперь вся статика, которую грузят сами компоненты, берётся от базового адреса, и сайт больше не обязан жить в корне домена (см. README); скрипты и стили, подключаемые тегами, хост подключает через `~/`. ([#5974](https://github.com/joinrpg/joinrpg-net/issues/5974))
