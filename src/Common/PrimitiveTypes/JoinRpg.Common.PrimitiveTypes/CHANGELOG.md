# Изменения JoinRpg.Common.PrimitiveTypes

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

## 2026.10.0 — 2026-12-27

### Добавлено
- `TelegramMessageThreadId` — тема (топик) форума супергруппы Telegram, `message_thread_id` в Bot API. ([#6493](https://github.com/joinrpg/joinrpg-net/issues/6493))
- `TelegramSendTarget` — адресат отправки в Telegram: `TelegramChatId` и необязательная тема; `TelegramChatId` преобразуется в него неявно. ([#6493](https://github.com/joinrpg/joinrpg-net/issues/6493))
- `Email.IsWellFormed(string?)` — строгая проверка адреса перед сохранением: local-part — dot-atom по RFC 5322 из ASCII (без точки в начале, в конце и двух подряд), домен — ASCII-метки из букв, цифр и дефиса, меток не меньше двух. Такие адреса принимает почтовый сервис; конструктор `Email` по-прежнему лоялен к уже сохранённым адресам. ([#4936](https://github.com/joinrpg/joinrpg-net/issues/4936))
- `ITypedEntityId<TSelf>` — интерфейс типов с `[TypedEntityId]`: строгий разбор `TryParseExact` и шаблон `ExactPattern`. Его реализует код, созданный генератором той же версии. ([#6841](https://github.com/joinrpg/joinrpg-net/pull/6841))

### Изменено
- `UserDisplayName`: если ник не задан, отображаемое имя — часть email до `@`; ФИО вместо ника больше не подставляется и доступно только в `FullName`. ([#6700](https://github.com/joinrpg/joinrpg-net/pull/6700))

## 2026.9.919 — 2026-12-17

Видимых изменений нет.

## 2026.9.911 — 2026-12-16

Видимых изменений нет.

## 2026.9.895 — 2026-12-15

### Добавлено
- `DateRange`: `FromDuration(begin, days)` — период из начала и длительности (`days >= 1`), `DurationDays`,
  `IsSingleDay`, `Contains(date)`, `Overlaps(other)`, `HasStarted(today)`, `HasEnded(today)`. Все границы
  включительно. ([#6449](https://github.com/joinrpg/joinrpg-net/issues/6449))

## 2026.9.884 — 2026-12-11

### Добавлено
- `SendingResult.RetryAfter`: опциональная минимальная задержка перед следующей попыткой, указанная внешним сервисом.
- `Region` и `MacroRegion`: субрегионы и макрорегионы КогдаИгры (значения равны `sub_region_id` и
  `region_id` справочника kogda-igra.ru и не должны меняться). `RegionMapping.ToMacroRegion()` —
  макрорегион субрегиона, `RegionMapping.GetRegions()` — все субрегионы макрорегиона.
- `RegionMapping.ToRegion(int?)`: субрегион по числовому id из API КогдаИгры, `null` — id вне справочника.

### Изменено
- `TypedEntityIdTypeConverter` превращает пустую строку или строку из пробелов в `null`, а не бросает
  `FormatException`: пустое значение в конфигурации (`"Project": ""`, пустая env-переменная) означает
  «не задано», как у `long?`. Конвертер не знает, nullable ли свойство, поэтому то же касается и
  обязательных (`required`) свойств — биндер `required` не проверяет, отсутствующий ключ и раньше давал
  `null`. Обязательность проверяйте валидацией опций (`ValidateOnStart`). ([#6418](https://github.com/joinrpg/joinrpg-net/pull/6418))

## 2026.9.786 — 2026-11-25

Видимых изменений нет.

## 2026.9.760 — 2026-11-22

### Ломающие изменения
- Пакет собирается под `net11.0` (был `net10.0`). Переход: поднять `TargetFramework` потребляющего проекта до `net11.0`. ([#6213](https://github.com/joinrpg/joinrpg-net/issues/6213))
- `TelegramSocialLink`: конструктор и `FromOptional` по умолчанию считают ссылку верифицированной (`isVerified = true`) — chat id получают только из привязанного ExternalLogin. Переход: для неверифицированных данных (чужой ввод, legacy-поля) передавайте `isVerified: false`. `TryParse` по-прежнему возвращает неверифицированную ссылку. ([#6228](https://github.com/joinrpg/joinrpg-net/pull/6228))

## 2026.9.668 — 2026-11-08

### Добавлено
- `SendingResult`: состояние «не отправлялось» — фабрика `Skipped(string? reason)` и флаг `IsSkipped` (попытки не было вовсе, в отличие от постоянной ошибки адресата), плюс опциональное поле `Message` с сообщением об ошибке или причине пропуска для показа человеку. ([#6165](https://github.com/joinrpg/joinrpg-net/pull/6165))

## 2026.9.651 — 2026-11-07

### Добавлено
- Типизированные Id и строковые типы-значения (`[TypedEntityId]`, `[TypedStringValue]`): XML-комментарии у сгенерированных членов — видны в IntelliSense (собрано генератором 2026.9.533). ([#6008](https://github.com/joinrpg/joinrpg-net/pull/6008))

## 2026.9.533 — 2026-10-29

### Ломающие изменения
- `UserInfoHeader`: обязательный параметр `AvatarIdentification? Avatar`. Переход: передавать id аватарки или `null`. ([#5905](https://github.com/joinrpg/joinrpg-net/pull/5905))

### Добавлено
- `Email`, `PhoneNumber`, `VkId`, `LiveJournalId`, `BornName`, `SurName`, `FatherName`, `PrefferedName`, `MarkdownString`: константы `MinLength` и `MaxLength`. ([#5885](https://github.com/joinrpg/joinrpg-net/pull/5885))
- Пакет: README.md и CHANGELOG.md, лицензия MIT. ([#5948](https://github.com/joinrpg/joinrpg-net/pull/5948), [#5950](https://github.com/joinrpg/joinrpg-net/pull/5950))

## 2026.9.438

### Добавлено
- `UserIdentification`, `AvatarIdentification`, `KogdaIgraIdentification`, `TelegramChatId`: атрибут `[TypeConverter]` — читаются биндером конфигурации из строки (собрано генератором 2026.9.363). ([#5790](https://github.com/joinrpg/joinrpg-net/pull/5790))

### Удалено
- Зависимость `Microsoft.Build.Tasks.Git`. ([#5856](https://github.com/joinrpg/joinrpg-net/pull/5856))

## 2026.9.363

### Добавлено
- `TypedEntityIdTypeConverter<T>`: разбор типизированного Id из строки. ([#5787](https://github.com/joinrpg/joinrpg-net/pull/5787))

Более ранние версии — [история коммитов](https://github.com/joinrpg/joinrpg-net/commits/master/src/Common/PrimitiveTypes/JoinRpg.Common.PrimitiveTypes).
