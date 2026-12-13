# Вырезает чёрный фон из PNG (генерация ассетов) и сохраняет спрайт с альфой.
# Использование: powershell -ExecutionPolicy Bypass -File .\Tools\Make-AlphaFromBlack.ps1 -Source "in.png" -Dest "out.png"
param(
    [Parameter(Mandatory = $true)][string]$Source,
    [Parameter(Mandatory = $true)][string]$Dest,
    # Доля яркости, ниже которой пиксель считается фоном (0..1)
    [double]$Floor = 0.10,
    # Доля яркости, выше которой пиксель считается полностью непрозрачным
    [double]$Ceil = 0.35,
    # Отступ вокруг содержимого при обрезке, px
    [int]$Margin = 6
)

Add-Type -AssemblyName System.Drawing

$src = [System.Drawing.Bitmap]::FromFile((Resolve-Path $Source).Path)
$w = $src.Width
$h = $src.Height
$dst = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

$minX = $w; $minY = $h; $maxX = -1; $maxY = -1
for ($y = 0; $y -lt $h; $y++) {
    for ($x = 0; $x -lt $w; $x++) {
        $c = $src.GetPixel($x, $y)
        $lum = ([math]::Max($c.R, [math]::Max($c.G, $c.B))) / 255.0
        if ($lum -le $Floor) {
            $dst.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(0, 0, 0, 0))
            continue
        }
        $a = 1.0
        if ($lum -lt $Ceil) { $a = ($lum - $Floor) / ($Ceil - $Floor) }
        # Снимаем подмешанный чёрный: цвет делим на альфу, чтобы край не темнел
        $r = [math]::Min(255, [int]([math]::Round($c.R / [math]::Max($a, 0.001))))
        $g = [math]::Min(255, [int]([math]::Round($c.G / [math]::Max($a, 0.001))))
        $b = [math]::Min(255, [int]([math]::Round($c.B / [math]::Max($a, 0.001))))
        $alpha = [int]([math]::Round($a * 255))
        $dst.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($alpha, $r, $g, $b))
        if ($x -lt $minX) { $minX = $x }
        if ($x -gt $maxX) { $maxX = $x }
        if ($y -lt $minY) { $minY = $y }
        if ($y -gt $maxY) { $maxY = $y }
    }
}
$src.Dispose()

if ($maxX -lt 0) {
    $dst.Dispose()
    throw "Содержимое не найдено: весь кадр попал в фон. Понизьте -Floor."
}

$left = [math]::Max(0, $minX - $Margin)
$top = [math]::Max(0, $minY - $Margin)
$right = [math]::Min($w - 1, $maxX + $Margin)
$bottom = [math]::Min($h - 1, $maxY + $Margin)
$rect = New-Object System.Drawing.Rectangle($left, $top, ($right - $left + 1), ($bottom - $top + 1))
$cropped = $dst.Clone($rect, $dst.PixelFormat)
$dst.Dispose()

$destDir = Split-Path -Parent $Dest
if ($destDir -and -not (Test-Path $destDir)) { New-Item -ItemType Directory -Path $destDir -Force | Out-Null }
$cropped.Save((Join-Path (Get-Location) $Dest), [System.Drawing.Imaging.ImageFormat]::Png)
$outW = $cropped.Width
$outH = $cropped.Height
$cropped.Dispose()

"OK $Dest ${outW}x${outH} (crop $left,$top .. $right,$bottom)"
