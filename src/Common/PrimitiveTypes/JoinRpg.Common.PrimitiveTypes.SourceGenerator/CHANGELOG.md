# Изменения JoinRpg.Common.PrimitiveTypes.SourceGenerator

Формат — по мотивам [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).

## Не выпущено

## 2026.10.0 — 2026-12-27

### Добавлено
- `[TypedEntityId]`: `TryParseExact` принимает только каноническую строку из `ToString()` (`GameId(5)`, но не `5`), `ExactPattern` — регулярное выражение той же формы. Сгенерированный тип реализует `ITypedEntityId<T>`, поэтому нужен `JoinRpg.Common.PrimitiveTypes` той же версии. ([#6841](https://github.com/joinrpg/joinrpg-net/pull/6841))

## 2026.9.919 — 2026-12-17

### Добавлено
- `[TypedEntityId]`: Id может наследоваться от record с абстрактными свойствами — `Id`, свойства вложенных Id и совпадающие по имени позиционные параметры генерируются с `override`. ([#6492](https://github.com/joinrpg/joinrpg-net/pull/6492))

## 2026.9.911 — 2026-12-16

Видимых изменений нет.

## 2026.9.895 — 2026-12-15

Видимых изменений нет.

## 2026.9.884 — 2026-12-11

Видимых изменений нет.

## 2026.9.786 — 2026-11-25

Видимых изменений нет.

## 2026.9.760 — 2026-11-22

### Изменено
- Сгенерированный код рассчитан на `JoinRpg.Common.PrimitiveTypes` с TFM `net11.0`: потребляющий проект должен таргетить `net11.0`. Сам генератор по-прежнему собирается под `netstandard2.0` и требует `PrivateAssets="all"`; версию пакета по-прежнему держите равной версии `JoinRpg.Common.PrimitiveTypes`. ([#6213](https://github.com/joinrpg/joinrpg-net/issues/6213))

## 2026.9.668 — 2026-11-08

Видимых изменений нет.

## 2026.9.651 — 2026-11-07

Видимых изменений нет.

## 2026.9.533 — 2026-10-29

### Добавлено
- Пакет: README.md и CHANGELOG.md, лицензия MIT. ([#5948](https://github.com/joinrpg/joinrpg-net/pull/5948), [#5950](https://github.com/joinrpg/joinrpg-net/pull/5950))
- `[TypedEntityId]`, `[TypedStringValue]`: у сгенерированных членов есть XML-комментарии — видны в IntelliSense, CS1591 на них нет. ([#5982](https://github.com/joinrpg/joinrpg-net/pull/5982))

## 2026.9.438

### Добавлено
- `[TypedStringValue]`: константы `MinLength` и `MaxLength` из параметров атрибута. ([#5878](https://github.com/joinrpg/joinrpg-net/pull/5878))

## 2026.9.363

### Ломающие изменения
- `[TypedEntityId]`: генерирует `[TypeConverter]` на `TypedEntityIdTypeConverter<T>` из PrimitiveTypes 2026.9.363+ — тип читается биндером конфигурации. Переход: обновить `JoinRpg.Common.PrimitiveTypes` вместе с генератором и убрать свой `[TypeConverter]` с таких типов. ([#5787](https://github.com/joinrpg/joinrpg-net/pull/5787))

Более ранние версии — [история коммитов](https://github.com/joinrpg/joinrpg-net/commits/master/src/Common/PrimitiveTypes/JoinRpg.Common.PrimitiveTypes.SourceGenerator).
