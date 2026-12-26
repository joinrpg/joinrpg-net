### Ломающие изменения
- Удалён `SiteBannerOptions`, секция конфигурации `SiteBanner` больше не читается: баннеры joinrpg.ru теперь хранятся в БД. Переход: если баннер из конфигурации нужен, завести свой класс настроек и зарегистрировать его через `AddOptions<T>().BindConfiguration("SiteBanner")`. ([#6743](https://github.com/joinrpg/joinrpg-net/pull/6743))
