<#
.SYNOPSIS
Переносит опубликованные строки PublicAPI.Unshipped.txt в PublicAPI.Shipped.txt.

.DESCRIPTION
Запускается из nuget-publish.yml после публикации, в рабочей копии свежего master, после
Stamp-Changelog.ps1. Строки берутся из Unshipped на коммите, с которого публиковали
(-PublishedRef), — из корневого и из фрагментов changes/*/ (docs/nuget-packages.md#фрагменты-изменений):
добавленное в master позже не опубликовано и остаётся в Unshipped.
Со строками опубликованного Unshipped:
- обычная строка — в Shipped, из Unshipped (корневого или фрагмента, где она сейчас) убирается;
- `*REMOVED*<символ>` — символ убирается из Shipped, сама строка — из Unshipped; если в master
  отметку уже сняли (символ вернули), символ остаётся в корневом Unshipped как новый;
- строка, которой в master уже нет ни в одном Unshipped (символ убрали или изменили после
  публикации), — в Shipped, а в корневой Unshipped — `*REMOVED*<строка>`.
Опустевший фрагмент удаляется.
Подавления опубликованного коммита больше не нужны: CompatibilitySuppressions.xml — корневой и
фрагментов — удаляется, если в master его не меняли. Повторный запуск ничего не меняет.

.PARAMETER PublishedRef
Коммит, с которого публиковали.
#>
param(
    [Parameter(Mandatory)] [string] $PublishedRef
)

$ErrorActionPreference = 'Stop'
# Коды git проверяются вручную: «файла нет на коммите» — не ошибка. nuget-publish.yml включает
# этот флаг, скрипт его наследует — выключаем.
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'PublicApiFile.ps1')
. (Join-Path $PSScriptRoot 'ChangeFragments.ps1')
# Вывод git читается в кодировке консоли; без UTF-8 кириллица в значениях по умолчанию не совпадёт.
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

& git -C $repoRoot rev-parse --verify --quiet "${PublishedRef}^{commit}" > $null
if ($LASTEXITCODE -ne 0) { throw "Нет коммита $PublishedRef" }

function Get-Published([string] $relative) {
    $text = & git -C $repoRoot show "${PublishedRef}:$relative" 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    return , @($text)
}

$roots = Get-ChildItem -Path (Join-Path $repoRoot 'src') -Filter PublicAPI.Unshipped.txt -Recurse |
    Where-Object { -not (Test-InChangeFragment (Get-RelativePath $_.FullName)) }
foreach ($file in $roots) {
    $dir = $file.DirectoryName
    $relativeDir = Get-RelativePath $dir
    $relative = Get-RelativePath $file.FullName

    # Опубликованный Unshipped — объединение корневого и фрагментов на опубликованном коммите.
    $publishedFiles = @($relative) + @(Get-PublishedChangeFragments $PublishedRef $relativeDir 'PublicAPI.Unshipped.txt')
    $publishedLines = [System.Collections.Generic.List[string]]::new()
    $anyPublished = $false
    foreach ($path in $publishedFiles) {
        $lines = Get-Published $path
        if ($null -eq $lines) { continue }
        $anyPublished = $true
        foreach ($line in $lines) {
            if ($line -ne '' -and $line -ne '#nullable enable' -and -not $publishedLines.Contains($line)) { $publishedLines.Add($line) }
        }
    }
    if (-not $anyPublished) {
        Write-Host "${relative}: нет на $PublishedRef, пропускаю"
        continue
    }

    $shippedPath = Join-Path $dir 'PublicAPI.Shipped.txt'
    $shipped = Read-ApiFile $shippedPath
    $unshipped = [ordered]@{ $file.FullName = Read-ApiFile $file.FullName }
    foreach ($fragment in Get-ChangeFragments $dir 'PublicAPI.Unshipped.txt') { $unshipped[$fragment] = Read-ApiFile $fragment }
    $rootUnshipped = $unshipped[$file.FullName]
    function Remove-FromUnshipped([string] $line) {
        $found = $false
        foreach ($lines in $unshipped.Values) { if ($lines.Remove($line)) { $found = $true } }
        return $found
    }

    $moved = 0
    foreach ($line in $publishedLines) {
        if ($line.StartsWith('*REMOVED*')) {
            $symbol = $line.Substring('*REMOVED*'.Length)
            $removedFromShipped = $shipped.Remove($symbol)
            if (Remove-FromUnshipped $line) { $moved++; continue }
            # Отметку сняли в master после публикации: символ вернули, а в опубликованной версии его нет.
            if ($removedFromShipped) { $rootUnshipped.Add($symbol); $moved++ }
            continue
        }
        # Повторный запуск: строка уже перенесена.
        if ($shipped.Contains($line)) {
            [void] (Remove-FromUnshipped $line)
            continue
        }
        $shipped.Add($line)
        if (-not (Remove-FromUnshipped $line)) {
            Write-Host "::notice file=$relative::Символ убран или изменён в master после публикации, в Unshipped добавлен *REMOVED*: $line"
            $rootUnshipped.Add("*REMOVED*$line")
        }
        $moved++
    }
    Write-ApiFile $shippedPath $shipped
    foreach ($path in $unshipped.Keys) {
        if ($path -ne $file.FullName -and $unshipped[$path].Count -eq 0) {
            Remove-ChangeFragment $path
            Write-Host "$(Get-RelativePath $path): перенесён целиком, удалён"
            continue
        }
        Write-ApiFile $path $unshipped[$path]
    }
    Write-Host "${relative}: перенесено $moved"

    $suppressionFiles = @(Join-Path $dir 'CompatibilitySuppressions.xml') + @(Get-ChangeFragments $dir 'CompatibilitySuppressions.xml')
    foreach ($suppressions in $suppressionFiles) {
        if (-not (Test-Path $suppressions)) { continue }
        $suppressionsRelative = Get-RelativePath $suppressions
        $published = Get-Published $suppressionsRelative
        # Файла не было на опубликованном коммите — подавление для того, что ещё не вышло.
        if ($null -eq $published) { continue }
        $current = [System.IO.File]::ReadAllLines($suppressions)
        # Файл от GenerateCompatibilitySuppressionFile бывает с BOM: ReadAllLines его снимает, git show — нет.
        if ((@($published) -join "`n").TrimStart([char] 0xFEFF) -ceq ($current -join "`n")) {
            Remove-ChangeFragment $suppressions
            Write-Host "${suppressionsRelative}: удалён"
        }
        else {
            Write-Host "::warning file=$suppressionsRelative::Изменён после публикации, оставлен — устаревшие подавления убрать руками"
        }
    }
}
