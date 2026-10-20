<#
    Единый скрипт бэкапа Unity-проекта.

    Копирует Assets, Packages, ProjectSettings, UserSettings (без Library/Temp/Logs -
    кэш пересоздаётся сам) и проверяет целостность по количеству файлов.
    По умолчанию старые бэкапы НЕ удаляются (Keep = 0 = хранить все).

    Пример:
        powershell -ExecutionPolicy Bypass -File .\Tools\Backup-UnityProject.ps1 `
            -ProjectPath "D:\...\MyGame" -Description "outline-fix"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$ProjectPath,
    [string]$Description = 'backup',
    [int]$Keep = 0
)

$ErrorActionPreference = 'Stop'
$folders = @('Assets', 'Packages', 'ProjectSettings', 'UserSettings')

$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path.TrimEnd('\')
$projectName = Split-Path -Leaf $ProjectPath
$stamp = (Get-Date).ToString('yyyy-MM-dd_HHmm')
$safeDesc = ($Description -replace '[^\w\-]', '_').Trim('_')
$backupRoot = Join-Path (Split-Path -Parent $ProjectPath) '_backups'
$projectBackupRoot = Join-Path $backupRoot $projectName
$dest = Join-Path $projectBackupRoot ("{0}_{1}" -f $stamp, $safeDesc)

Write-Host "Проект : $ProjectPath"
Write-Host "Бэкап  : $dest"

foreach ($f in $folders) {
    if (-not (Test-Path -LiteralPath (Join-Path $ProjectPath $f))) {
        Write-Warning "Папка $f отсутствует - пропускаю."
    }
}
if (-not (Test-Path -LiteralPath $dest)) {
    New-Item -ItemType Directory -Path $dest -Force | Out-Null
}

$sw = [System.Diagnostics.Stopwatch]::StartNew()
foreach ($f in $folders) {
    $src = Join-Path $ProjectPath $f
    if (-not (Test-Path -LiteralPath $src)) { continue }
    Write-Host "  копирую $f ..."
    Copy-Item -LiteralPath $src -Destination $dest -Recurse -Force
}
$sw.Stop()

# --- проверка целостности --------------------------------------------------
# Считаем файлы один раз в источнике и один раз в копии, без Library/Temp/Logs.
function Get-SourceFileCount([string]$root) {
    $count = 0
    foreach ($f in $folders) {
        $src = Join-Path $root $f
        if (-not (Test-Path -LiteralPath $src)) { continue }
        $count += (Get-ChildItem -LiteralPath $src -Recurse -File -Force |
                   Where-Object { $_.FullName -notmatch '\\(Library|Temp|Logs|obj)\\' }).Count
    }
    return $count
}

$srcCount = Get-SourceFileCount $ProjectPath
$dstCount = Get-SourceFileCount $dest

Write-Host ""
Write-Host "Файлов в источнике : $srcCount"
Write-Host "Файлов в копии     : $dstCount"
if ($srcCount -ne $dstCount) {
    throw "НАРУШЕНА ЦЕЛОСТНОСТЬ: $srcCount != $dstCount. Бэкап непригоден."
}
Write-Host "Целостность        : OK"
Write-Host "Время              : $([int]$sw.Elapsed.TotalSeconds) c"

# --- ротация (только если явно задан -Keep > 0) -----------------------------
if ($Keep -gt 0 -and (Test-Path -LiteralPath $projectBackupRoot)) {
    $old = Get-ChildItem -LiteralPath $projectBackupRoot -Directory |
           Sort-Object Name -Descending
    if ($old.Count -gt $Keep) {
        foreach ($d in $old[$Keep..($old.Count - 1)]) {
            Write-Host "  удаляю старый бэкап: $($d.Name)"
            Remove-Item -LiteralPath $d.FullName -Recurse -Force
        }
    }
}

Write-Host ""
Write-Host "ГОТОВО: $dest"