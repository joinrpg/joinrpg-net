# Фрагменты изменений пакета: changes/<задача>/{CHANGELOG.md,PublicAPI.Unshipped.txt,CompatibilitySuppressions.xml}
# рядом с .csproj (docs/nuget-packages.md#фрагменты-изменений). Общие для скриптов в scripts/.
# Ожидает $repoRoot у вызывающего.

$changesDirName = 'changes'

# Лежит ли путь (относительный от корня репозитория: в абсолютном `changes` может встретиться выше)
# внутри каталога фрагментов — тогда это не корневой файл пакета.
function Test-InChangeFragment([string] $path) {
    $segments = $path.Replace('\', '/').Split('/')
    return $segments -contains $changesDirName
}

# Фрагменты файла $fileName в рабочей копии, в порядке имён задач (ordinal).
function Get-ChangeFragments([string] $packageDir, [string] $fileName) {
    $changes = Join-Path $packageDir $changesDirName
    if (-not (Test-Path $changes)) { return @() }
    $dirs = [string[]] @(Get-ChildItem -Path $changes -Directory | ForEach-Object Name)
    [Array]::Sort($dirs, [StringComparer]::Ordinal)
    $result = @($dirs | ForEach-Object { Join-Path (Join-Path $changes $_) $fileName } | Where-Object { Test-Path $_ })
    return $result
}

# Фрагменты файла $fileName на коммите $ref: пути относительно корня репозитория, в порядке имён задач.
function Get-PublishedChangeFragments([string] $ref, [string] $relativePackageDir, [string] $fileName) {
    $prefix = "$relativePackageDir/$changesDirName/"
    $paths = & git -C $repoRoot ls-tree -r --name-only $ref -- $prefix 2>$null
    if ($LASTEXITCODE -ne 0) { return @() }
    $result = [string[]] @($paths | Where-Object {
        $rest = $_.Substring($prefix.Length).Split('/')
        $rest.Count -eq 2 -and $rest[1] -eq $fileName
    })
    [Array]::Sort($result, [StringComparer]::Ordinal)
    return $result
}

# Удаляет файл фрагмента, а за ним и каталог задачи, если в нём ничего не осталось.
function Remove-ChangeFragment([string] $path) {
    if (Test-Path $path) { Remove-Item $path }
    $dir = Split-Path -Parent $path
    if ((Test-Path $dir) -and -not (Get-ChildItem -Path $dir -Force)) { Remove-Item $dir }
}

function Get-RelativePath([string] $path) {
    return [System.IO.Path]::GetRelativePath($repoRoot, $path).Replace('\', '/')
}
