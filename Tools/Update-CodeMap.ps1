# Generates Docs/CODE_MAP.md: type -> file -> one-line role (game code only).
# Role text = first description comment in the file (project convention).
param(
    [string]$ProjectPath = (Split-Path $PSScriptRoot -Parent),
    [string]$OutFile = "Docs/CODE_MAP.md"
)

$assets = Join-Path $ProjectPath 'Assets'
$outPath = Join-Path $ProjectPath $OutFile

# Only these top folders are game code; everything else is store assets (summarized).
$gamePrefixes = @('Scripts/', 'Tests/', 'Items/', 'Editor/')

$declRegex = [regex]'^\s*(?:public|internal|private|protected)?\s*(?:static\s+|abstract\s+|sealed\s+|partial\s+|readonly\s+|new\s+)*(class|struct|interface|enum)\s+([A-Za-z_][A-Za-z0-9_]*)'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Get-Role([string[]]$lines, [int]$declIndex) {
    $candidate = $null
    for ($i = $declIndex - 1; $i -ge 0 -and $i -ge $declIndex - 40; $i--) {
        $t = $lines[$i].Trim()
        if ($t -eq '') { continue }
        if ($t -match '^(\[|using |namespace |#|\*)') { continue }
        if ($t -match '^//\s*[-=*_#]{3,}\s*$') { continue }
        if ($t -match '^//') {
            # Многострочный шапка-комментарий: берём самую верхнюю строку блока, а не последнюю.
            $top = $t
            for ($j = $i - 1; $j -ge 0; $j--) {
                $p = $lines[$j].Trim()
                if ($p -match '^//' -and $p -notmatch '^//\s*[-=*_#]{3,}\s*$') { $top = $p } else { break }
            }
            $candidate = ($top -replace '^//\s?', '').Trim()
            if ($candidate -match '^[-=*_#]{3,}$') { $candidate = $null; continue }
            break
        }
        if ($t -match '^(public|internal|private|protected|static|abstract|sealed|partial)\b') { continue }
        break
    }
    if (-not $candidate) {
        foreach ($l in ($lines | Select-Object -First 25)) {
            $t = $l.Trim()
            if ($t -match '^//') {
                $c = ($t -replace '^//\s?', '').Trim()
                if ($c -notmatch '^[-=*_#]{3,}$' -and $c -ne '') { $candidate = $c; break }
            }
        }
    }
    if (-not $candidate) { return '' }
    $candidate = $candidate -replace '\s+', ' '
    if ($candidate.Length -gt 110) { $candidate = $candidate.Substring(0, 107) + '...' }
    return $candidate.Replace('|', '/')
}

$rows = @()
$vendor = @{}

foreach ($file in Get-ChildItem -Path $assets -Recurse -Filter *.cs -File -ErrorAction SilentlyContinue) {
    $full = $file.FullName
    $rel = $full.Substring($assets.Length + 1).Replace('\', '/')
    $lines = [System.IO.File]::ReadAllLines($full, [System.Text.Encoding]::UTF8)

    $declIndex = -1
    $kind = 'class'
    $name = $null
    for ($i = 0; $i -lt [Math]::Min($lines.Count, 400); $i++) {
        $m = $declRegex.Match($lines[$i])
        if ($m.Success) {
            $kind = $m.Groups[1].Value
            $name = $m.Groups[2].Value
            $declIndex = $i
            break
        }
    }
    if (-not $name) { continue }

    $isGame = $false
    foreach ($p in $gamePrefixes) { if ($rel.StartsWith($p)) { $isGame = $true; break } }

    if (-not $isGame) {
        $top = ($rel -split '/')[0]
        if (-not $vendor.ContainsKey($top)) { $vendor[$top] = @{ Files = 0; Types = 0 } }
        $vendor[$top].Files++
        $vendor[$top].Types++
        continue
    }

    $dir = [System.IO.Path]::GetDirectoryName($rel)
    $rows += [pscustomobject]@{
        Folder = if ($dir) { $dir.Replace('\', '/') } else { '.' }
        Name   = $name
        Kind   = $kind
        Path   = $rel
        Role   = (Get-Role $lines $declIndex)
    }
}

$rows = $rows | Sort-Object Folder, Name
$noRole = ($rows | Where-Object { $_.Role -eq '' }).Count
$total = $rows.Count
$vendorFiles = 0
$vendorTypes = 0
foreach ($k in $vendor.Keys) { $vendorFiles += $vendor[$k].Files; $vendorTypes += $vendor[$k].Types }

$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# CODE_MAP.md — карта кода проекта')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('> Файл **сгенерирован** скриптом `Tools/Update-CodeMap.ps1`. Руками не править.')
[void]$sb.AppendLine('> Обновлять после создания / переименования / удаления любого `.cs`:')
[void]$sb.AppendLine('> `powershell -ExecutionPolicy Bypass -File .\Tools\Update-CodeMap.ps1`')
[void]$sb.AppendLine('> Роль берётся из первой строки `//` в файле. Нет комментария → `—`.')
[void]$sb.AppendLine('')
[void]$sb.AppendLine("**Игровых типов:** $total · **без описания:** $noRole · **пути от `Assets/`**")
[void]$sb.AppendLine('')

$grouped = $rows | Group-Object Folder | Sort-Object Name
foreach ($g in $grouped) {
    [void]$sb.AppendLine("## $($g.Name)")
    [void]$sb.AppendLine('')
    [void]$sb.AppendLine('| Тип | Файл | Роль |')
    [void]$sb.AppendLine('|---|---|---|')
    foreach ($r in ($g.Group | Sort-Object Name)) {
        $role = if ($r.Role -eq '') { '—' } else { $r.Role }
        $typeCell = if ($r.Kind -eq 'class') { $r.Name } else { "$($r.Name) ($($r.Kind))" }
        [void]$sb.AppendLine("| ``$typeCell`` | ``$($r.Path)`` | $role |")
    }
    [void]$sb.AppendLine('')
}

[void]$sb.AppendLine('## Сторонние ассеты (в карту не включены)')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('> Стор-ассеты: не читать и не сканировать. Нужен класс оттуда — точечный `grep` по имени.')
[void]$sb.AppendLine("> Всего: **$vendorFiles** файлов с типами (**$vendorTypes** типов).")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| Папка | Файлов |')
[void]$sb.AppendLine('|---|---|')
foreach ($k in ($vendor.Keys | Sort-Object)) {
    [void]$sb.AppendLine("| ``$k`` | $($vendor[$k].Files) |")
}
[void]$sb.AppendLine('')

[System.IO.File]::WriteAllText($outPath, $sb.ToString(), $utf8)
Write-Host "CODE_MAP: $total game types ($noRole without description), $vendorFiles vendor files -> $outPath"
