### Ломающие изменения
- `ContactLink`, `EmailLink`, `PhoneLink`, `VkLink`, `LiveJournalLink` переименованы в `JoinContactLink`, `JoinEmailLink`, `JoinPhoneLink`, `JoinVkLink`, `JoinLiveJournalLink`. Переход: поменять имя тега. ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
- `VkLink.Link` → `JoinVkLink.UserName`, `TelegramLink.Link` → `JoinTelegramLink.UserName` (это имя, а не адрес ссылки). Переход: `<JoinTelegramLink UserName="joinrpg" />`, `<JoinVkLink UserName="..." />`. ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
### Добавлено
- `JoinContactLink` и обёртки: параметр `AdditionalAttributes` — атрибуты выводятся на `<a>` (без ссылки или в свёрнутом виде — на корень), `class` дописывается. ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
- `JoinPhoneLink`, `JoinVkLink`, `JoinLiveJournalLink`: параметр `Collapse` — только иконка, как у почты и Telegram. ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
- `JoinIconType.LiveJournal`. ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
### Изменено
- `TelegramLink` переименован в `JoinTelegramLink`; старое имя — устаревший (`[Obsolete]`) наследник, будет удалён в следующем выпуске. ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
- Контактные ссылки: классы `join-contact-link`, `join-contact-link__icon`, `__prefix`, `__link`, `--collapsed` вместо inline-стилей; ВК и ЖЖ показывают иконку вместо префикса «ВК:»/«ЖЖ:»; подсказка свёрнутой ссылки — «Сеть: контакт» («Почта: …», «Telegram: …»). ([#6555](https://github.com/joinrpg/joinrpg-net/issues/6555))
