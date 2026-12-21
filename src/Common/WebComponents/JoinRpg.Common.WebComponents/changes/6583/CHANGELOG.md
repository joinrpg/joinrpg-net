### Ломающие изменения
- `SettingsPanelBase.Model` больше не параметр (и не `[SupplyParameterFromForm]`): это защищённое свойство с моделью, загруженной `LoadModel` один раз при инициализации. Переход: модель читать только из наследника (наследники обращаются к `Model` как раньше); снаружи её не задать и не прочитать. ([#6583](https://github.com/joinrpg/joinrpg-net/issues/6583))

### Исправлено
- `SettingsPanelBase`: исключение проверки формы после правки поля уходит в `ErrorBoundary`, а не роняет рендерер (обработчик был `async void`). ([#6583](https://github.com/joinrpg/joinrpg-net/issues/6583))
