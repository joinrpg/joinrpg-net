<#
.SYNOPSIS
Переносит записи «Не выпущено» и фрагментов changes/*/CHANGELOG.md пакетов в раздел опубликованной версии.

.DESCRIPTION
Запускается из nuget-publish.yml после публикации, в рабочей копии свежего master. Записи берутся
на коммите, с которого публиковали (-PublishedRef): из раздела «Не выпущено» CHANGELOG.md и из
фрагментов changes/<задача>/CHANGELOG.md (docs/nuget-packages.md#фрагменты-изменений). То, что
влили в master позже, в пакет не попало и остаётся. В master опубликованные записи убираются из
«Не выпущено» и из фрагментов (опустевший фрагмент удаляется), а под «Не выпущено» появляется
раздел `## <версия> — <дата>`. Подразделы в нём — в порядке «Ломающие изменения», «Добавлено»,
«Изменено», «Удалено», «Исправлено»; записи — сначала из «Не выпущено», потом из фрагментов по
именам задач. Если у пакета не было записей — раздел с «Видимых изменений нет.»: пакеты выходят
одной версией.

Запись, исправленная или удалённая в master после публикации, выводится предупреждением: в
разделе версии остаётся опубликованный текст, а правку надо разобрать руками.

Тот же скрипт перед упаковкой (nuget-publish.yml, -PublishedRef HEAD) собирает раздел версии в
CHANGELOG, который кладётся в пакет, а в CI PR (-PublishedRef HEAD, результат выбрасывается)
проверяет, что записи и фрагменты разбираются.

.PARAMETER Version
Опубликованная версия.

.PARAMETER PublishedRef
Коммит, с которого публиковали.
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $PublishedRef,
    [string] $Date = (Get-Date -Format 'yyyy-MM-dd')
)

$ErrorActionPreference = 'Stop'
# Коды git проверяются вручную: «файла нет на коммите» — не ошибка. Вызывающий (nuget-publish.yml)
# включает этот флаг, а скрипт наследует его.
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'ChangeFragments.ps1')
$unreleasedHeader = '## Не выпущено'
$sectionOrder = @('### Ломающие изменения', '### Добавлено', '### Изменено', '### Удалено', '### Исправлено')
# Вывод git читается в кодировке консоли; без UTF-8 кириллица заголовков не совпадёт.
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

& git -C $repoRoot rev-parse --verify --quiet "${PublishedRef}^{commit}" > $null
if ($LASTEXITCODE -ne 0) { throw "Нет коммита $PublishedRef" }

# Записи по подразделам: подраздел → записи в исходном порядке, запись может занимать
# несколько строк (все строки после `- `, не начинающиеся с подраздела, — продолжение
# последней записи). Всё, что не подраздел, не запись и не продолжение, — ошибка:
# при перезаписи такая строка потерялась бы. В CHANGELOG.md читается раздел «Не выпущено»,
# во фрагменте — весь файл, разделов `## ` в нём быть не должно.
function Read-Entries([string[]] $lines, [string] $relative, [bool] $fragment) {
    $sections = [ordered]@{}
    $inUnreleased = $fragment
    $current = $null
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line.StartsWith('## ')) {
            if ($fragment) { throw "${relative}: во фрагменте не бывает разделов `## `, только подразделы `### `: $line" }
            $inUnreleased = $line -eq $unreleasedHeader
            continue
        }
        if (-not $inUnreleased) { continue }
        if ($line.Trim() -eq '') {
            # Пустая строка — разделитель, но не внутри записи: если дальше продолжение,
            # разрыв молча потерялся бы.
            if ($current -and $sections[$current].Count -gt 0) {
                $next = $null
                for ($j = $i + 1; $j -lt $lines.Count; $j++) {
                    if ($lines[$j].Trim() -ne '') { $next = $lines[$j]; break }
                }
                if ($null -ne $next -and -not $next.StartsWith('## ') -and -not $next.StartsWith('### ') -and -not $next.StartsWith('- ')) {
                    throw "${relative}: пустая строка внутри записи не поддерживается (уберите разрыв или разбейте на две записи)"
                }
            }
            continue
        }
        if ($line.StartsWith('### ')) {
            $current = $line
            if (-not $sections.Contains($current)) { $sections[$current] = [System.Collections.Generic.List[string]]::new() }
        }
        elseif ($line.StartsWith('- ') -and $current) {
            $sections[$current].Add($line)
        }
        elseif ($current -and $sections[$current].Count -gt 0) {
            # Продолжение многострочной записи: запись целиком — юнит переноса и сравнения.
            $last = $sections[$current].Count - 1
            $sections[$current][$last] = $sections[$current][$last] + "`r`n" + $line
        }
        else {
            throw "${relative}: строка не подраздел и не запись (продолжение записи? подвал под последним разделом? запись до подраздела?): $line"
        }
    }
    if ($fragment -and -not @($sections.Values | Where-Object { $_.Count -gt 0 })) {
        throw "${relative}: во фрагменте нет ни одной записи"
    }
    return $sections
}

# Файлы под changes/ — только changes/<задача>/<известное имя>: иначе фрагмент молча не попал бы в выпуск.
$fragmentFileNames = @('CHANGELOG.md', 'PublicAPI.Unshipped.txt', 'CompatibilitySuppressions.xml')
function Assert-ChangeFragmentsLayout([string] $packageDir) {
    $changes = Join-Path $packageDir $changesDirName
    if (-not (Test-Path $changes)) { return }
    foreach ($f in Get-ChildItem -Path $changes -Recurse -File -Force) {
        $rest = [System.IO.Path]::GetRelativePath($changes, $f.FullName).Replace('\', '/').Split('/')
        if ($rest.Count -ne 2 -or $fragmentFileNames -cnotcontains $rest[1]) {
            throw "$(Get-RelativePath $f.FullName): под $changesDirName/ бывают только $changesDirName/<задача>/{$($fragmentFileNames -join ',')} (docs/nuget-packages.md#фрагменты-изменений)"
        }
    }
}

# Подразделы в принятом порядке, незнакомые — следом, в порядке появления.
function Get-OrderedSections($sections) {
    $known = @($sectionOrder | Where-Object { $sections.Contains($_) })
    $other = @($sections.Keys | Where-Object { $sectionOrder -notcontains $_ })
    return @($known) + @($other)
}

function Add-Entries($target, $sections) {
    foreach ($section in $sections.Keys) {
        if (-not $target.Contains($section)) { $target[$section] = [System.Collections.Generic.List[string]]::new() }
        foreach ($e in $sections[$section]) { $target[$section].Add($e) }
    }
}

function Write-Text([string] $path, [System.Collections.Generic.List[string]] $lines) {
    $text = ($lines -join "`r`n").TrimEnd() + "`r`n"
    [System.IO.File]::WriteAllText($path, $text, [System.Text.UTF8Encoding]::new($false))
}

$changelogs = Get-ChildItem -Path (Join-Path $repoRoot 'src') -Filter CHANGELOG.md -Recurse |
    Where-Object { -not (Test-InChangeFragment (Get-RelativePath $_.FullName)) }
foreach ($file in $changelogs) {
    $dir = $file.DirectoryName
    $relativeDir = Get-RelativePath $dir
    $relative = Get-RelativePath $file.FullName
    $lines = [System.IO.File]::ReadAllLines($file.FullName)
    if ($lines | Where-Object { $_ -eq "## $Version" -or $_.StartsWith("## $Version ") }) {
        Write-Host "${relative}: $Version уже проставлена, пропускаю"
        continue
    }

    $publishedText = & git -C $repoRoot show "${PublishedRef}:$relative" 2>$null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "${relative}: нет на $PublishedRef, пропускаю"
        continue
    }
    Assert-ChangeFragmentsLayout $dir
    # Опубликованные записи — по файлам: из файла в master убираются только те, что были в нём
    # (одинаковая формулировка в новом фрагменте — новая запись, а не опубликованная).
    function New-EntrySet($sections) {
        $set = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($entries in $sections.Values) { foreach ($e in $entries) { [void] $set.Add($e) } }
        return , $set
    }
    $rootPublished = Read-Entries @($publishedText) $relative $false
    $published = [ordered]@{}
    Add-Entries $published $rootPublished
    $releasedByFile = @{ $file.FullName = (New-EntrySet $rootPublished) }
    foreach ($fragment in Get-PublishedChangeFragments $PublishedRef $relativeDir 'CHANGELOG.md') {
        $fragmentText = & git -C $repoRoot show "${PublishedRef}:$fragment"
        if ($LASTEXITCODE -ne 0) { throw "Не прочитать $fragment на $PublishedRef" }
        $sections = Read-Entries @($fragmentText) $fragment $true
        Add-Entries $published $sections
        $releasedByFile[[System.IO.Path]::GetFullPath((Join-Path $repoRoot $fragment))] = New-EntrySet $sections
    }
    $releasedCount = (New-EntrySet $published).Count

    $remaining = Read-Entries $lines $relative $false
    $fragments = [ordered]@{}
    foreach ($fragment in Get-ChangeFragments $dir 'CHANGELOG.md') {
        $fragments[[System.IO.Path]::GetFullPath($fragment)] = Read-Entries ([System.IO.File]::ReadAllLines($fragment)) (Get-RelativePath $fragment) $true
    }
    $emptySet = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $current = @{ $file.FullName = $remaining }
    foreach ($path in $fragments.Keys) { $current[$path] = $fragments[$path] }
    foreach ($path in $releasedByFile.Keys) {
        $inMaster = $emptySet
        if ($current.ContainsKey($path)) { $inMaster = New-EntrySet $current[$path] }
        foreach ($e in $releasedByFile[$path]) {
            if (-not $inMaster.Contains($e)) {
                Write-Host "::warning file=$(Get-RelativePath $path)::Запись исправлена или удалена в master после публикации: $($e.Replace("`r`n", '%0A'))"
            }
        }
    }
    $released = $releasedByFile[$file.FullName]

    $result = [System.Collections.Generic.List[string]]::new()
    $skip = $false
    foreach ($line in $lines) {
        if ($line.StartsWith('## ')) {
            $skip = $false
            if ($line -eq $unreleasedHeader) {
                $result.Add($line)
                $result.Add('')
                foreach ($section in $remaining.Keys) {
                    $left = @($remaining[$section] | Where-Object { -not $released.Contains($_) })
                    if ($left.Count -eq 0) { continue }
                    $result.Add($section)
                    foreach ($e in $left) { $result.Add($e) }
                    $result.Add('')
                }
                $result.Add("## $Version — $Date")
                $result.Add('')
                if ($releasedCount -eq 0) {
                    $result.Add('Видимых изменений нет.')
                    $result.Add('')
                }
                else {
                    foreach ($section in Get-OrderedSections $published) {
                        if ($published[$section].Count -eq 0) { continue }
                        $result.Add($section)
                        # Одинаковая запись из двух фрагментов — в разделе версии один раз.
                        foreach ($e in [System.Linq.Enumerable]::Distinct([string[]] $published[$section])) { $result.Add($e) }
                        $result.Add('')
                    }
                }
                $skip = $true
                continue
            }
        }
        if ($skip) { continue }
        $result.Add($line)
    }
    Write-Text $file.FullName $result

    foreach ($fragment in $fragments.Keys) {
        $sections = $fragments[$fragment]
        # Не `$x = if ...`: вывод if разворачивает HashSet в конвейер.
        $releasedHere = $emptySet
        if ($releasedByFile.ContainsKey($fragment)) { $releasedHere = $releasedByFile[$fragment] }
        $left = [System.Collections.Generic.List[string]]::new()
        $changed = $false
        foreach ($section in $sections.Keys) {
            $entries = @($sections[$section] | Where-Object { -not $releasedHere.Contains($_) })
            if ($entries.Count -ne $sections[$section].Count) { $changed = $true }
            if ($entries.Count -eq 0) { continue }
            $left.Add($section)
            foreach ($e in $entries) { $left.Add($e) }
            $left.Add('')
        }
        if (-not $changed) { continue }
        if ($left.Count -eq 0) {
            Remove-ChangeFragment $fragment
            Write-Host "$(Get-RelativePath $fragment): опубликован, удалён"
        }
        else {
            Write-Text $fragment $left
        }
    }
    Write-Host "${relative}: $Version, записей: $releasedCount"
}
