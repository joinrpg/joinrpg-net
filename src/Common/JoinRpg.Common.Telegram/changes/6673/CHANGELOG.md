### Добавлено
- `AddJoinRpgTelegram`: proxy можно задать корневой секцией `OutboundProxy` (`Address`, `Username`, `Password`) — при непустом `Address` она целиком заменяет `Telegram:Proxy`. Без неё поведение прежнее. ([#6673](https://github.com/joinrpg/joinrpg-net/issues/6673))

### Исправлено
- Логин и пароль, вписанные прямо в адрес proxy (`http://user:password@host`), больше не попадают в лог. ([#6673](https://github.com/joinrpg/joinrpg-net/issues/6673))
