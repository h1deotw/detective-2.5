# Splits Assets/Scripts/UI/InventoryUI.cs into partial-class files by line ranges.
# Dry run by default; -Apply writes the files (original is copied to %TEMP% first).
param(
    [string]$ProjectPath = (Split-Path $PSScriptRoot -Parent),
    [switch]$Apply
)

$src = Join-Path $ProjectPath 'Assets/Scripts/UI/InventoryUI.cs'
$bytes = [System.IO.File]::ReadAllBytes($src)
$hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
$lines = [System.IO.File]::ReadAllLines($src, [System.Text.Encoding]::UTF8)

# Class declaration line and its opening brace.
$classLine = -1
for ($i = 0; $i -lt $lines.Count; $i++) {
    if ($lines[$i] -match '^public class InventoryUI') { $classLine = $i; break }
}
if ($classLine -lt 0) { throw 'InventoryUI class declaration not found' }

$header = [System.Collections.Generic.List[string]]::new()
for ($i = 0; $i -le $classLine; $i++) {
    $text = $lines[$i]
    if ($i -eq $classLine) { $text = $text -replace '^public class InventoryUI', 'public partial class InventoryUI' }
    $header.Add($text)
}
$usings = @($header | Where-Object { $_ -match '^using ' })

# Contiguous slices (1-based, inclusive). The class closing brace is line $lines.Count - 1.
$slices = @(
    @{ File = 'InventoryUI.cs';             Role = $null
       From = 16;   To = 209 }
    @{ File = 'InventoryUI.Drag.cs';        Role = 'InventoryUI, часть drag&drop: захват предмета, призрак под курсором, подсветка сетки, отмена.'
       From = 210;  To = 381 }
    @{ File = 'InventoryUI.Keyboard.cs';    Role = 'InventoryUI, часть клавиатура/мышь: Update, Tab, 1-9, Q, рамка выбора, поворот и бросок.'
       From = 382;  To = 891 }
    @{ File = 'InventoryUI.State.cs';       Role = 'InventoryUI, часть состояние: открытие/закрытие, курсор, подписки на Inventory, Refresh.'
       From = 892;  To = 1027 }
    @{ File = 'InventoryUI.Draw.cs';        Role = 'InventoryUI, часть отрисовка: слоты, иконки, превью 3D, тексты, цвета типов.'
       From = 1028; To = 1306 }
    @{ File = 'InventoryUI.Build.cs';       Role = 'InventoryUI, часть построения UI: канвас, панели, сетка, быстрый пояс, рука.'
       From = 1307; To = 1895 }
)

$uiDir = Join-Path $ProjectPath 'Assets/Scripts/UI'
$plan = @()
foreach ($s in $slices) {
    $body = @()
    for ($i = $s.From; $i -le $s.To; $i++) { $body += $lines[$i - 1] }
    $plan += [pscustomobject]@{ File = $s.File; Role = $s.Role; Lines = $body.Count; From = $s.From; To = $s.To; Body = $body }
}

$plan | ForEach-Object { "{0,-26} {1,5} lines  ({2}..{3})" -f $_.File, $_.Lines, $_.From, $_.To }

if (-not $Apply) { Write-Host 'DRY RUN. Add -Apply to write.'; return }

# Keep the untouched original outside Assets so Unity never reimports it.
$backup = Join-Path $env:TEMP ('InventoryUI.cs.' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.bak')
Copy-Item $src $backup
Write-Host "BACKUP: $backup"

$enc = New-Object System.Text.UTF8Encoding($hasBom)
$written = @()

foreach ($p in $plan) {
    $out = New-Object System.Collections.Generic.List[string]
    if ($p.File -eq 'InventoryUI.cs') {
        foreach ($h in $header) { $out.Add($h) }
    }
    else {
        foreach ($u in $usings) { $out.Add($u) }
        $out.Add('')
        $out.Add("// $($p.Role)")
        $out.Add('public partial class InventoryUI')
    }
    $out.Add('{')

    # Trim leading/trailing blank lines of the slice.
    $body = [System.Collections.Generic.List[string]]::new()
    foreach ($b in $p.Body) { $body.Add($b) }
    while ($body.Count -gt 0 -and $body[0].Trim() -eq '') { $body.RemoveAt(0) }
    while ($body.Count -gt 0 -and $body[$body.Count - 1].Trim() -eq '') { $body.RemoveAt($body.Count - 1) }
    foreach ($b in $body) { $out.Add($b) }
    $out.Add('}')

    $path = Join-Path $uiDir $p.File
    $text = ($out -join "`r`n") + "`r`n"
    [System.IO.File]::WriteAllText($path, $text, $enc)
    $written += $path
}

Write-Host "WROTE: $($written.Count) files"
$written | ForEach-Object { "  {0,-26} {1} KB" -f [System.IO.Path]::GetFileName($_), [math]::Round((Get-Item $_).Length/1KB,1) }
