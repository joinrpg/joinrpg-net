# Автоматическая классификация issue

Workflow [`classify-issue.yml`](../.github/workflows/classify-issue.yml) запускается на каждый новый issue
и с помощью LLM (Claude Code CLI, модель Claude Haiku):

- ставит тип: Bug, Feature или Task;
- добавляет issue в подходящий [проект организации](https://github.com/orgs/joinrpg/projects), а на пересечении тем — в два.

Уже заданный тип не меняется; issue, который уже лежит хотя бы в одном проекте, никуда не добавляется.
Если модель не уверена в проекте, issue остаётся без проекта. Внутренние технические задачи (N+1, индексы БД, джобы,
рефакторинг) в проекты функций не попадают: они идут в профильный технический проект или остаются без проекта.

Для старого issue или повторного прогона: Actions → «Классификация issue» → Run workflow, указать номер.

## Как улучшить выбор проекта

Список проектов читается из GitHub при каждом запуске, новый проект подхватывается сам. Модель видит
название проекта, короткое описание (Short description в настройках проекта) и заголовки десяти последних
issue в нём. Если проекты путаются — уточните описание. Сборные проекты без темы исключаются в
`$excludedProjects` в [`Classify-Issue.ps1`](../scripts/Classify-Issue.ps1).

## Токен Claude

Секрет `CLAUDE_CODE_OAUTH_TOKEN` — токен подписки Claude, запросы расходуют её лимиты. Токен действует год.
Чтобы выпустить новый, выполните `claude setup-token` и запишите результат в секрет:
`gh secret set CLAUDE_CODE_OAUTH_TOKEN --repo joinrpg/joinrpg-net`.

## Настройка доступа к проектам

`GITHUB_TOKEN` не видит проекты организации, нужен GitHub App, установленный в организации `joinrpg`
на репозиторий `joinrpg-net`:

- права: Organization → Projects: Read and write; Repository → Issues: Read-only;
- webhook не нужен;
- в репозитории: переменная `ISSUE_CLASSIFIER_CLIENT_ID` (Client ID приложения) и секрет
  `ISSUE_CLASSIFIER_PRIVATE_KEY` (содержимое `.pem`).

Пока переменной нет, workflow ставит только тип.

## Безопасность

Репозиторий публичный, текст issue может содержать prompt injection. Поэтому модель работает без инструментов
и без токенов GitHub, а её ответ проверяет скрипт. Названия и номера проектов в логи не выводятся.

Принятые риски:

- названия, описания и примеры issue закрытых проектов уходят в Anthropic вместе с запросом;
- тип issue виден всем, поэтому специально составленным текстом можно по одному ответу за issue угадывать,
  есть ли среди проектов закрытый с таким-то названием. Секретов в названиях и описаниях проектов быть не должно;
- при ошибках доступа и лимитов (401, 403, 404, 429) ответ API выводится в публичный лог, в нём могут быть
  идентификаторы аккаунта.

## Проверка локально

```powershell
$env:PROJECTS_TOKEN = gh auth token   # нужен scope project
$dir = "$env:TEMP/classify"
./scripts/Classify-Issue.ps1 -Mode Prepare -Issue 6712 -WorkDir $dir
Get-Content -Raw "$dir/prompt.md" | claude -p --model haiku --safe-mode --strict-mcp-config --tools "" --output-format json --json-schema (Get-Content -Raw "$dir/schema.json") > "$dir/result.json"
./scripts/Classify-Issue.ps1 -Mode Apply -Issue 6712 -WorkDir $dir -WhatIf
```
