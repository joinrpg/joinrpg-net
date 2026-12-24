### Ломающие изменения
- `AddJoinRpgAuthentication()` запрашивает ещё и scope `email`: в `IJoinUserLoginHandler.HandleLoginAsync` приходят claims `email` и `email_verified`. Переход: до обновления пакета разрешить scope `email` своему клиенту на id.joinrpg.ru (`/admin/oauthclients`), иначе вход перестанет работать. ([kogda-igra-net#89](https://github.com/joinrpg/kogda-igra-net/issues/89))
