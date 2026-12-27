# Изменения JoinRpg.Common.KogdaIgraClient

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

## 2026.10.0 — 2026-12-27

Видимых изменений нет.

## 2026.9.919 — 2026-12-17

Видимых изменений нет.

## 2026.9.911 — 2026-12-16

Видимых изменений нет.

## 2026.9.895 — 2026-12-15

Видимых изменений нет.

## 2026.9.884 — 2026-12-11

### Ломающие изменения
- `KogdaIgraGameInfo`: новый последний позиционный параметр `SubRegionId` (`int?`) — числовой код субрегиона проведения игры (`sub_region_id` в API КогдаИгры), `null` — API его не вернула. Переход: в вызовы конструктора и позиционную деконструкцию добавить `SubRegionId`.

## 2026.9.786 — 2026-11-25

### Ломающие изменения
- `KogdaIgraGameInfo`: новый последний позиционный параметр `Status` (`int?`) — числовой код статуса игры на КогдаИгре (`status` в их API), `null` — API его не вернула. Переход: в вызовы конструктора и позиционную деконструкцию добавить `Status`.

## 2026.9.760 — 2026-11-22

### Ломающие изменения
- Пакет собирается под `net11.0` (был `net10.0`). Переход: поднять `TargetFramework` потребляющего проекта до `net11.0`. ([#6213](https://github.com/joinrpg/joinrpg-net/issues/6213))

## 2026.9.668 — 2026-11-08

Видимых изменений нет.

## 2026.9.651 — 2026-11-07

Видимых изменений нет.

## 2026.9.533 — 2026-10-29

### Ломающие изменения
- `KogdaIgraGameInfo`: новый последний позиционный параметр `IsDeleted` — игра удалена на КогдаИгре. Переход: в вызовы конструктора и позиционную деконструкцию добавить `IsDeleted`. ([#5966](https://github.com/joinrpg/joinrpg-net/pull/5966))
- `GetGameInfo`: на пустом и битом ответе — `KogdaIgraEmptyResponseException` и `KogdaIgraParseException` вместо `JsonException` и `Exception`. Переход: вместо `JsonException` ловить исключения клиента. ([#5977](https://github.com/joinrpg/joinrpg-net/pull/5977))

### Добавлено
- Пакет: описание и адрес репозитория в метаданных, README дополнен, CHANGELOG.md. ([#5948](https://github.com/joinrpg/joinrpg-net/pull/5948), [#5953](https://github.com/joinrpg/joinrpg-net/pull/5953))

## 2026.9.438

### Изменено
- Зависимости `Microsoft.Extensions.*` — 10.0.14. ([#5868](https://github.com/joinrpg/joinrpg-net/pull/5868))

## 2026.9.363

Видимых изменений нет.

Более ранние версии — [история коммитов](https://github.com/joinrpg/joinrpg-net/commits/master/src/Common/JoinRpg.Common.KogdaIgraClient).
