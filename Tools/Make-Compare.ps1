# Собирает сравнительный лист из крупных рендеров: сетка с подписями
param(
    [string]$SourceDir = "_previews\char_closeup",
    [string]$Pattern = "*__full.png",
    [string]$Out = "_previews\char_closeup\compare_full.png",
    [int]$cellW = 460,
    [int]$cellH = 690,
    [int]$cols = 3
)

Add-Type -AssemblyName System.Drawing

$files = Get-ChildItem -Path $SourceDir -Filter $Pattern | Sort-Object Name
if ($files.Count -eq 0) { Write-Error "no files for $Pattern"; exit 1 }

$labelH = 34
$pad = 10
$rows = [math]::Ceiling($files.Count / $cols)
$sheetW = $cols * ($cellW + $pad) + $pad
$sheetH = $rows * ($cellH + $labelH + $pad) + $pad

$bmp = New-Object System.Drawing.Bitmap $sheetW, $sheetH
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(18, 19, 22))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$font = New-Object System.Drawing.Font("Consolas", 12, [System.Drawing.FontStyle]::Bold)
$brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(235, 235, 240))
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = [System.Drawing.StringAlignment]::Center
$sf.LineAlignment = [System.Drawing.StringAlignment]::Center

$i = 0
foreach ($f in $files) {
    $label = $f.BaseName -replace '__full$', ''
    $img = [System.Drawing.Image]::FromFile($f.FullName)
    $col = $i % $cols
    $row = [math]::Floor($i / $cols)
    $cx = $pad + $col * ($cellW + $pad) + $cellW / 2
    $cy = $pad + $row * ($cellH + $labelH + $pad)

    $scale = [math]::Min($cellW / $img.Width, $cellH / $img.Height)
    $dw = [int]($img.Width * $scale)
    $dh = [int]($img.Height * $scale)
    $dx = [int]($cx - $dw / 2)
    $dy = [int]($cy + $cellH - $dh)
    $g.DrawImage($img, $dx, $dy, $dw, $dh)
    $img.Dispose()

    $g.DrawString($label, $font, $brush, (New-Object System.Drawing.RectangleF (($cx - $cellW / 2)), ($cy + $cellH + 2), $cellW, $labelH), $sf)
    $i++
}

$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()
Write-Output "$Out ($($files.Count))"
