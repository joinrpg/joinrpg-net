<#
.SYNOPSIS
Дописывает PublicAPI.Unshipped.txt NuGet-пакетов по предупреждениям RS0016/RS0017.

.DESCRIPTION
Код-фикс анализатора (и `dotnet format analyzers`) не трогает символы из сгенерированного кода —
Razor-компоненты и типы с [TypedEntityId]/[TypedStringValue]. Скрипт собирает пакет, берёт символы
из текста предупреждений и правит файлы сам:
- RS0016 (публичный символ не объявлен) — строка добавляется в PublicAPI.Unshipped.txt;
- RS0017 (объявленного символа нет) — строка убирается из Unshipped, а если она была в Shipped,
  в Unshipped добавляется `*REMOVED*<символ>`;
- RS0050 (символ помечен удалённым, но есть в коде — его вернули) — `*REMOVED*<символ>` убирается.

Строка ищется и убирается во всех Unshipped пакета — корневом и во фрагментах changes/*/, а новые
строки пишутся во фрагмент задачи (-Change). Без -Change — в корневой Unshipped, как раньше; так
параллельные PR конфликтуют в нём.

Без параметров обрабатывает все проекты с <IsPackable>true</IsPackable>. Порядок работы с
файлами — docs/nuget-packages.md.

.PARAMETER Project
Пути к .csproj. По умолчанию — все пакеты в src.

.PARAMETER Change
Имя фрагмента изменений — обычно номер issue: строки пишутся в changes/<Change>/PublicAPI.Unshipped.txt
(docs/nuget-packages.md#фрагменты-изменений).
#>
param(
    [string[]] $Project,
    [string] $Change
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'PublicApiFile.ps1')
. (Join-Path $PSScriptRoot 'ChangeFragments.ps1')

if ($Change -and ($Change.Contains('/') -or $Change.Contains('\') -or $Change.StartsWith('.'))) {
    throw "-Change — имя каталога, без пути: $Change"
}

if (-not $Project) {
    $Project = Get-ChildItem -Path (Join-Path $repoRoot 'src') -Filter *.csproj -Recurse |
        Where-Object {
            $text = Get-Content $_.FullName -Raw
            # Генератор API не учитывает, см. Directory.Build.targets.
            $text.Contains('<IsPackable>true</IsPackable>') -and -not $text.Contains('<IsRoslynComponent>true</IsRoslynComponent>')
        } |
        ForEach-Object FullName
}

# Текст предупреждений нужен по-английски: по нему выделяется символ.
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
# Без UTF-8 кириллица в значениях по умолчанию (`= "Ошибка…"`) приходит кракозябрами и не
# совпадает с символом анализатора.
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

function Get-QuotedSymbol([string] $line, [string] $prefix, [string] $suffix) {
    $start = $line.IndexOf($prefix)
    if ($start -lt 0) { return $null }
    $start += $prefix.Length
    $end = $line.IndexOf($suffix, $start)
    if ($end -lt 0) { return $null }
    return $line.Substring($start, $end - $start)
}

foreach ($csproj in $Project) {
    $csprojPath = (Resolve-Path $csproj).Path
    $dir = Split-Path -Parent $csprojPath
    Write-Host "== $csprojPath"

    $shippedPath = Join-Path $dir 'PublicAPI.Shipped.txt'
    $unshippedPath = Join-Path $dir 'PublicAPI.Unshipped.txt'
    # Без `#nullable enable` анализатор выдаёт символы без аннотаций `!`/`?`.
    foreach ($path in $shippedPath, $unshippedPath) {
        if (-not (Test-Path $path)) {
            [System.IO.File]::WriteAllText($path, "#nullable enable`r`n", [System.Text.UTF8Encoding]::new($false))
        }
    }

    # ForceNoAlign: строки не переносятся по ширине консоли, путь к проекту в конце строки цел.
    $output = & dotnet build $csprojPath -c Release --no-incremental -tl:off '-clp:ForceNoAlign;NoSummary' -p:JoinPublicApiAsWarnings=true 2>&1
    if ($LASTEXITCODE -ne 0) {
        $output | Write-Host
        throw "Сборка $csprojPath упала"
    }

    $added = [System.Collections.Generic.HashSet[string]]::new()
    $removed = [System.Collections.Generic.HashSet[string]]::new()
    $restored = [System.Collections.Generic.HashSet[string]]::new()
    foreach ($item in $output) {
        $line = "$item"
        # Предупреждения одного проекта; ссылки на другие проекты обрабатываются их собственным запуском.
        if (-not $line.Contains("[$csprojPath]")) { continue }
        if ($line.Contains('RS0016')) {
            $symbol = Get-QuotedSymbol $line "Symbol '" "' is not part of the declared public API"
            if ($symbol) { [void] $added.Add($symbol) }
        }
        elseif ($line.Contains('RS0017')) {
            $symbol = Get-QuotedSymbol $line "Symbol '" "' is part of the declared API"
            if ($symbol) { [void] $removed.Add($symbol) }
        }
        elseif ($line.Contains('RS0050')) {
            $symbol = Get-QuotedSymbol $line "Symbol '" "' is marked as removed but it isn't deleted"
            if ($symbol) { [void] $restored.Add($symbol) }
        }
    }

    $shippedLines = Read-ApiFile $shippedPath
    # Все Unshipped пакета: строку, объявленную в любом из них, анализатор считает объявленной.
    $unshipped = [ordered]@{ $unshippedPath = Read-ApiFile $unshippedPath }
    foreach ($fragment in Get-ChangeFragments $dir 'PublicAPI.Unshipped.txt') { $unshipped[$fragment] = Read-ApiFile $fragment }
    $targetPath = $unshippedPath
    if ($Change) {
        $targetPath = Join-Path (Join-Path (Join-Path $dir $changesDirName) $Change) 'PublicAPI.Unshipped.txt'
        if (-not $unshipped.Contains($targetPath)) { $unshipped[$targetPath] = [System.Collections.Generic.List[string]]::new() }
    }
    $target = $unshipped[$targetPath]
    function Remove-FromUnshipped([string] $line) {
        $found = $false
        foreach ($lines in $unshipped.Values) { if ($lines.Remove($line)) { $found = $true } }
        return $found
    }

    foreach ($symbol in $removed) {
        if (Remove-FromUnshipped $symbol) { continue }
        if ($shippedLines.Contains($symbol)) { $target.Add("*REMOVED*$symbol") }
    }
    foreach ($symbol in $restored) { [void] (Remove-FromUnshipped "*REMOVED*$symbol") }
    foreach ($symbol in $added) {
        # Символ вернули после удаления — снимаем отметку об удалении.
        if (Remove-FromUnshipped "*REMOVED*$symbol") { continue }
        $target.Add($symbol)
    }

    Write-ApiFile $shippedPath $shippedLines
    foreach ($path in $unshipped.Keys) {
        if ($path -ne $unshippedPath -and $unshipped[$path].Count -eq 0) {
            Remove-ChangeFragment $path
            continue
        }
        New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
        Write-ApiFile $path $unshipped[$path]
    }
    Write-Host "   добавлено $($added.Count), убрано $($removed.Count), возвращено $($restored.Count)"
}

Write-Host 'Проверить: dotnet build --no-incremental — инкрементальная сборка после скрипта может не показать RS0016.'
