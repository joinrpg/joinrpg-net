# Изменения JoinRpg.Common.EntityFrameworkCore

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

Видимых изменений нет.

## 2026.9.786 — 2026-11-25

Видимых изменений нет.

## 2026.9.760 — 2026-11-22

### Ломающие изменения
- Пакет собирается под `net11.0` (был `net10.0`). Переход: поднять `TargetFramework` потребляющего проекта до `net11.0`. ([#6213](https://github.com/joinrpg/joinrpg-net/issues/6213))

### Изменено
- `AddJoinEfCoreDbContext<TContext>()` — health check теперь по умолчанию помечается тегом `ready`
  (включается в readiness-пробу `/health/ready`). Перегрузка с `includeInReadyHealthCheck: false`
  отключает тег для баз, которые не нужны для обработки запросов. ([#6173](https://github.com/joinrpg/joinrpg-net/pull/6173))

## 2026.9.668 — 2026-11-08

Видимых изменений нет.

## 2026.9.651 — 2026-11-07

### Добавлено
- `AddJoinEfCoreDbContext<TContext>()` — регистрация DbContext: PostgreSQL (Npgsql), EntityFramework.Exceptions (бизнес-исключения вместо `DbUpdateException`), лог SQL в Debug в dev-режиме, health check `{имя строки подключения}-db` (Degraded при недоступности). Без строки подключения ничего не регистрирует и возвращает `false`. Перенесён из `JoinRpg.Common.WebInfrastructure` (namespace `JoinRpg.Common.EntityFrameworkCore`). ([#6024](https://github.com/joinrpg/joinrpg-net/pull/6041))

### Изменено
- Новые зависимости: `Npgsql.EntityFrameworkCore.PostgreSQL`, `EntityFrameworkCore.Exceptions.PostgreSQL`, `AspNetCore.HealthChecks.NpgSql`, `Microsoft.Extensions.Diagnostics.HealthChecks`, `Microsoft.Extensions.Hosting.Abstractions`, `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.Logging.Abstractions`. ([#6024](https://github.com/joinrpg/joinrpg-net/pull/6041))

## 2026.9.533 — 2026-10-29

### Добавлено
- Пакет: README.md и CHANGELOG.md, лицензия MIT. ([#5948](https://github.com/joinrpg/joinrpg-net/pull/5948), [#5953](https://github.com/joinrpg/joinrpg-net/pull/5953))

## 2026.9.438

### Изменено
- Зависимость `Microsoft.EntityFrameworkCore` — 10.0.14. ([#5872](https://github.com/joinrpg/joinrpg-net/pull/5872))

## 2026.9.363

Видимых изменений нет.

Более ранние версии — [история коммитов](https://github.com/joinrpg/joinrpg-net/commits/master/src/Common/JoinRpg.Common.EntityFrameworkCore).
