# Склеивает PNG в сетку с подписями — для сравнения рендеров одним кадром.
# Список берётся из манифеста: строки вида `путь|подпись` (подпись необязательна).
# Пример: .\Tools\Make-Montage.ps1 -Manifest "_previews/m.txt" -Out "out.png" -Cols 4 -CellW 460 -CellH 420
param(
    [Parameter(Mandatory = $true)][string]$Manifest,
    [string]$Out = "_previews/montage.png",
    [int]$Cols = 4,
    [int]$CellW = 460,
    [int]$CellH = 420,
    [string]$Bg = "#111316"
)
Add-Type -AssemblyName System.Drawing

$entries = @()
foreach ($line in (Get-Content -Path $Manifest -Encoding UTF8)) {
    $t = $line.Trim()
    if (-not $t -or $t.StartsWith("#")) { continue }
    $parts = $t -split '\|'
    $entries += [pscustomobject]@{ Path = $parts[0].Trim(); Label = if ($parts.Count -gt 1) { $parts[1].Trim() } else { "" } }
}
Write-Output ("entries=" + $entries.Count + " cols=" + $Cols)

$rows = [int][Math]::Ceiling([double]$entries.Count / [double]$Cols)
$w = $Cols * $CellW
$h = $rows * $CellH
$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.ColorTranslator]::FromHtml($Bg))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$bgBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml("#101216"))
$px = New-Object System.Drawing.Pen ([System.Drawing.ColorTranslator]::FromHtml("#2a2f36")), 1
$font = New-Object System.Drawing.Font("Segoe UI", 15, [System.Drawing.FontStyle]::Bold)
$sf = [System.Drawing.StringFormat]::GenericTypographic

for ($i = 0; $i -lt $entries.Count; $i++) {
    $cx = ($i % $Cols) * $CellW
    $cy = [int][Math]::Floor($i / $Cols) * $CellH
    $g.FillRectangle($bgBrush, $cx, $cy, $CellW, $CellH)
    $g.DrawRectangle($px, $cx, $cy, $CellW - 1, $CellH - 1)

    $path = $entries[$i].Path
    if (Test-Path $path) {
        $img = [System.Drawing.Image]::FromFile((Resolve-Path $path))
        $maxW = $CellW - 8
        $maxH = $CellH - 40
        $sc = [Math]::Min($maxW / $img.Width, $maxH / $img.Height)
        $dw = [int]($img.Width * $sc)
        $dh = [int]($img.Height * $sc)
        $dx = $cx + [int](($CellW - $dw) / 2)
        $dy = $cy + 4 + [int](($maxH - $dh) / 2)
        $g.DrawImage($img, $dx, $dy, $dw, $dh)
        $img.Dispose()
    }
    else {
        Write-Output ("MISS " + $path)
    }

    $label = if ($entries[$i].Label) { $entries[$i].Label } else { [System.IO.Path]::GetFileNameWithoutExtension($path) }
    $g.DrawString($label, $font, [System.Drawing.Brushes]::White, [float]($cx + 10), [float]($cy + $CellH - 30), $sf)
}

$g.Dispose()
$dir = Split-Path $Out -Parent
if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
$bmp.Save((Join-Path (Get-Location) $Out), [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Output "saved $Out ${w}x${h}"
