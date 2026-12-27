# Изменения JoinRpg.Common.WebInfrastructure.Interfaces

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

### Добавлено
- Бесконечные джобы: `IContinuousJob` (тело `ExecuteAsync` на всё время жизни хоста), регистрация `AddContinuousJob<TJob>()` (синглтон + маркер `RegisteredContinuousJob`, повторная регистрация падает). Хост — `AddContinuousJobs()` в `JoinRpg.Common.WebInfrastructure`. ([#6387](https://github.com/joinrpg/joinrpg-net/issues/6387))

### Изменено
- `IJoinTelegramHtmlSanitizer` помечен `[Obsolete]`: использовать `ITelegramHtmlPreparer` из `JoinRpg.Common.Telegram`; старый контракт будет удалён следующей итерацией.

## 2026.9.786 — 2026-11-25

### Добавлено
- Контракты файлового/S3-хранилища: `IFileDownloader` (скачивание по URL в поток с лимитом размера), `IFileS3Uploader` (загрузка потока в бакет с ретраями), `FileDownloadException` и опции `S3StorageOptions` (namespace `Files`/`S3`). Реализация (`AddJoinS3Storage`) — в `JoinRpg.Common.WebInfrastructure`.

## 2026.9.760 — 2026-11-22

### Ломающие изменения
- Пакет собирается под `net11.0` (был `net10.0`). Переход: поднять `TargetFramework` потребляющего проекта до `net11.0`. ([#6213](https://github.com/joinrpg/joinrpg-net/issues/6213))

## 2026.9.668 — 2026-11-08

### Добавлено
- Контракты HTML-санитайзеров (`IJoinHtmlSanitizer`: `Sanitize` + `IDisposable`, и профили `IJoinSimpleHtmlSanitizer`, `IJoinRemoveAllHtmlSanitizer`, `IJoinTelegramHtmlSanitizer`; namespace `HtmlSanitize`). Реализация (`AddJoinHtmlSanitizers`, пул `ObjectPool`) — в `JoinRpg.Common.WebInfrastructure`. Временный Obsolete-`JoinHtmlSanitizerLocator` связывает регистрацию со статическими вызовами до перевода рендеринга markdown на DI. ([#6164](https://github.com/joinrpg/joinrpg-net/pull/6164))

## 2026.9.651 — 2026-11-07

### Добавлено
- Первый выпуск: контракты фоновых джоб — `IJob`, `JobDelayAttribute`, `IJobRepository`, `JobId`, `IJobRunner`, `IJobRunnerFactory`, `RegisteredJob`, `JobsOptions` (секция `DailyJobs`), `IJobImpersonator` и регистрация `AddJob<TJob>()`. Выделены из `JoinRpg.Interfaces` (`IDailyJob`) и `JoinRpg.Common.WebInfrastructure` (`IDailyJobRepository`); реализация раннера — в `JoinRpg.Common.WebInfrastructure`.
