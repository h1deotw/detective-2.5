# Собирает контактные листы персонажей (сетка с подписями) из PNG-рендеров
param(
    [string]$SourceDir = "_previews\char_sheet",
    [string]$Group = "Male"
)

Add-Type -AssemblyName System.Drawing

$cellW = 250
$cellH = 380
$labelH = 26
$cols = 6
$pad = 8

$files = Get-ChildItem -Path $SourceDir -Filter "$Group`__*.png" | Sort-Object Name
if ($files.Count -eq 0) { Write-Error "no files for $Group"; exit 1 }

$rows = [math]::Ceiling($files.Count / $cols)
$sheetW = $cols * ($cellW + $pad) + $pad
$sheetH = $rows * ($cellH + $labelH + $pad) + $pad

$bmp = New-Object System.Drawing.Bitmap $sheetW, $sheetH
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(18, 19, 22))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$font = New-Object System.Drawing.Font("Consolas", 8, [System.Drawing.FontStyle]::Bold)
$brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(225, 225, 230))
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = [System.Drawing.StringAlignment]::Center
$sf.LineAlignment = [System.Drawing.StringAlignment]::Center

$i = 0
foreach ($f in $files) {
    $label = $f.BaseName.Substring($Group.Length + 2)
    $img = [System.Drawing.Image]::FromFile($f.FullName)

    # автообрезка по фону (фон рендера — тёмный однородный)
    $b = New-Object System.Drawing.Bitmap $img
    $bg = $b.GetPixel(2, 2)
    $minX = $b.Width; $maxX = 0; $minY = $b.Height; $maxY = 0
    for ($y = 0; $y -lt $b.Height; $y += 2) {
        for ($x = 0; $x -lt $b.Width; $x += 2) {
            $p = $b.GetPixel($x, $y)
            $d = [math]::Abs($p.R - $bg.R) + [math]::Abs($p.G - $bg.G) + [math]::Abs($p.B - $bg.B)
            if ($d -gt 24) {
                if ($x -lt $minX) { $minX = $x }
                if ($x -gt $maxX) { $maxX = $x }
                if ($y -lt $minY) { $minY = $y }
                if ($y -gt $maxY) { $maxY = $y }
            }
        }
    }
    if ($maxX -le $minX -or $maxY -le $minY) { $minX = 0; $minY = 0; $maxX = $b.Width - 1; $maxY = $b.Height - 1 }
    $minX = [math]::Max(0, $minX - 4); $minY = [math]::Max(0, $minY - 4)
    $maxX = [math]::Min($b.Width - 1, $maxX + 4); $maxY = [math]::Min($b.Height - 1, $maxY + 4)
    $cw = $maxX - $minX + 1
    $ch = $maxY - $minY + 1
    $b.Dispose()

    $col = $i % $cols
    $row = [math]::Floor($i / $cols)
    $cx = $pad + $col * ($cellW + $pad) + $cellW / 2
    $cy = $pad + $row * ($cellH + $labelH + $pad)

    $scale = [math]::Min($cellW / $cw, $cellH / $ch)
    $dw = [int]($cw * $scale)
    $dh = [int]($ch * $scale)
    $dx = [int]($cx - $dw / 2)
    $dy = [int]($cy + $cellH - $dh)

    $g.DrawImage($img, (New-Object System.Drawing.Rectangle $dx, $dy, $dw, $dh),
        (New-Object System.Drawing.Rectangle $minX, $minY, $cw, $ch),
        [System.Drawing.GraphicsUnit]::Pixel)
    $img.Dispose()

    $g.DrawString($label, $font, $brush, (New-Object System.Drawing.RectangleF (($cx - $cellW / 2)), ($cy + $cellH + 2), $cellW, $labelH), $sf)
    $i++
}

$out = Join-Path $SourceDir ("sheet_" + $Group + ".png")
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()
Write-Output "$out ($($files.Count) models)"
