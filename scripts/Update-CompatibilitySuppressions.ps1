<#
.SYNOPSIS
Записывает подавления package validation (CP*) для задуманного ломающего изменения пакета.

.DESCRIPTION
Упаковывает пакет со сверкой с опубликованной версией и генерацией подавлений. SDK пишет в выходной
файл все нужные подавления — и те, что уже лежат в корневом CompatibilitySuppressions.xml и в
чужих фрагментах. Скрипт оставляет только остальные и пишет их во фрагмент задачи
changes/<Change>/CompatibilitySuppressions.xml (docs/nuget-packages.md#фрагменты-изменений), а без
-Change — в корневой CompatibilitySuppressions.xml. Если ничего не осталось, файл удаляется.
Повторный запуск после правок кода пересчитывает файл задачи.

.PARAMETER Project
Путь к .csproj пакета.

.PARAMETER Change
Имя фрагмента изменений — обычно номер issue.

.PARAMETER BaselineVersion
Версия на nuget.org, с которой сверять. По умолчанию — последняя не-prerelease, как в CI.
#>
param(
    [Parameter(Mandatory)] [string] $Project,
    [string] $Change,
    [string] $BaselineVersion
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'ChangeFragments.ps1')
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

if ($Change -and ($Change.Contains('/') -or $Change.Contains('\') -or $Change.StartsWith('.'))) {
    throw "-Change — имя каталога, без пути: $Change"
}

$csprojPath = (Resolve-Path $Project).Path
$dir = Split-Path -Parent $csprojPath
$rootFile = Join-Path $dir 'CompatibilitySuppressions.xml'
$targetFile = $rootFile
if ($Change) { $targetFile = Join-Path (Join-Path (Join-Path $dir $changesDirName) $Change) 'CompatibilitySuppressions.xml' }

if (-not $BaselineVersion) {
    $id = [System.IO.Path]::GetFileNameWithoutExtension($csprojPath).ToLowerInvariant()
    $BaselineVersion = (Invoke-RestMethod "https://api.nuget.org/v3-flatcontainer/$id/index.json").versions |
        Where-Object { -not $_.Contains('-') } |
        Sort-Object { [version] $_ } |
        Select-Object -Last 1
    if (-not $BaselineVersion) { throw "На nuget.org нет версий ${id}: сравнивать не с чем" }
}
Write-Host "База — $BaselineVersion"

$generated = Join-Path ([System.IO.Path]::GetTempPath()) "suppressions-$([guid]::NewGuid()).xml"
try {
    # Version — любая выше опубликованной, без неё в файл попадёт лишний CP0003. Учёт PublicAPI —
    # предупреждениями: он не мешает узнать подавления.
    & dotnet pack $csprojPath -c Release -tl:off -p:Version=9999.0.0 `
        -p:PackageValidationBaselineVersion=$BaselineVersion `
        -p:GenerateCompatibilitySuppressionFile=true `
        "-p:ApiCompatSuppressionOutputFile=$generated" `
        -p:JoinPublicApiAsWarnings=true
    if ($LASTEXITCODE -ne 0) { throw "Упаковка $csprojPath упала" }

    # Подавление опознаётся по содержимому: DiagnosticId, Target, Left, Right и прочее.
    function Get-Key([System.Xml.XmlElement] $suppression) {
        return (@($suppression.ChildNodes | Where-Object { $_ -is [System.Xml.XmlElement] } |
            ForEach-Object { "$($_.LocalName)=$($_.InnerText)" }) -join "`n")
    }
    $others = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $otherFiles = @($rootFile) + @(Get-ChangeFragments $dir 'CompatibilitySuppressions.xml')
    foreach ($path in $otherFiles) {
        if ($path -eq $targetFile -or -not (Test-Path $path)) { continue }
        $xml = [xml] [System.IO.File]::ReadAllText($path)
        foreach ($s in $xml.DocumentElement.ChildNodes) {
            if ($s -is [System.Xml.XmlElement]) { [void] $others.Add((Get-Key $s)) }
        }
    }

    $kept = 0
    if (Test-Path $generated) {
        $doc = [xml] [System.IO.File]::ReadAllText($generated)
        foreach ($s in @($doc.DocumentElement.ChildNodes)) {
            if ($s -isnot [System.Xml.XmlElement]) { continue }
            if ($others.Contains((Get-Key $s))) { [void] $doc.DocumentElement.RemoveChild($s) }
            else { $kept++ }
        }
    }

    $relative = Get-RelativePath $targetFile
    if ($kept -eq 0) {
        if (Test-Path $targetFile) {
            if ($Change) { Remove-ChangeFragment $targetFile } else { Remove-Item $targetFile }
            Write-Host "${relative}: подавления не нужны, удалён"
        }
        else {
            Write-Host 'Подавления не нужны'
        }
        return
    }
    New-Item -ItemType Directory -Force (Split-Path -Parent $targetFile) | Out-Null
    $settings = [System.Xml.XmlWriterSettings]::new()
    $settings.Indent = $true
    $settings.Encoding = [System.Text.UTF8Encoding]::new($false)
    $writer = [System.Xml.XmlWriter]::Create($targetFile, $settings)
    try { $doc.Save($writer) } finally { $writer.Dispose() }
    Write-Host "${relative}: подавлений $kept"
}
finally {
    if (Test-Path $generated) { Remove-Item $generated }
}
