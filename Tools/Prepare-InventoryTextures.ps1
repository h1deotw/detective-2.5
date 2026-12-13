# Готовит растровые текстуры инвентаря из листа пользователя (чёрный фон -> альфа):
# - поляроидная рамка со скрепкой (окно под фото прозрачное) -> polaroid_frame.png
# - записка со штампом-сердцем и надписью из листа -> health_note.png
#   по умолчанию красная рукописная надпись вычищается; с -KeepNoteText остаётся как в листе
# Использование: powershell -ExecutionPolicy Bypass -File .\Tools\Prepare-InventoryTextures.ps1
param(
    [string]$SheetPath = "_previews\refs_uploads\ref_polaroid_sheet.png",
    [string]$OutDir = "Assets\Resources\UI\Inventory",
    [double]$Floor = 0.08,
    [double]$Ceil = 0.30,
    [int]$Gap = 20,
    [int]$Margin = 6,
    [switch]$KeepNoteText
)
Add-Type -AssemblyName System.Drawing

$root = (Get-Location).Path
$srcPath = Join-Path $root $SheetPath
# OutDir может быть как относительным (от корня проекта), так и абсолютным путём.
if ([System.IO.Path]::IsPathRooted($OutDir)) { $destDir = $OutDir } else { $destDir = Join-Path $root $OutDir }
if (-not (Test-Path $destDir)) { New-Item -ItemType Directory -Path $destDir -Force | Out-Null }

$img = [System.Drawing.Bitmap]::FromFile($srcPath)
$W = [int]$img.Width
$H = [int]$img.Height

# --- 1. Карта содержимого и поиск вертикальных разрывов между блоками
$colUsed = New-Object 'int[]' $W
for ($y = 0; $y -lt $H; $y++) {
    for ($x = 0; $x -lt $W; $x++) {
        $c = $img.GetPixel($x, $y)
        if ([math]::Max($c.R, [math]::Max($c.G, $c.B)) / 255.0 -gt $Floor) { $colUsed[$x]++ }
    }
}
$regions = New-Object System.Collections.ArrayList
$runStart = -1
$empty = 0
for ($x = 0; $x -lt $W; $x++) {
    if ($colUsed[$x] -gt 0) {
        if ($runStart -lt 0) { $runStart = $x }
        $empty = 0
    } else {
        if ($runStart -ge 0) {
            $empty++
            if ($empty -ge $Gap) { [void]$regions.Add(@($runStart, ($x - $empty))); $runStart = -1; $empty = 0 }
        }
    }
}
if ($runStart -ge 0) { [void]$regions.Add(@($runStart, ($W - 1))) }
"Блоков в листе: $($regions.Count)"

# Вырезает блок: автообрезка по содержимому + чёрный фон в альфу (с устранением подмешанного чёрного)
function Get-Block([int]$left, [int]$right) {
    $top = $H; $bottom = -1
    for ($y = 0; $y -lt $H; $y++) {
        for ($x = $left; $x -le $right; $x++) {
            $c = $img.GetPixel($x, $y)
            if ([math]::Max($c.R, [math]::Max($c.G, $c.B)) / 255.0 -gt $Floor) {
                if ($y -lt $top) { $top = $y }
                if ($y -gt $bottom) { $bottom = $y }
            }
        }
    }
    $l = [math]::Max(0, $left - $Margin)
    $r = [math]::Min($W - 1, $right + $Margin)
    $t = [math]::Max(0, $top - $Margin)
    $bt = [math]::Min($H - 1, $bottom + $Margin)



    $cw = $r - $l + 1
    $ch = $bt - $t + 1
    $bmp = New-Object System.Drawing.Bitmap($cw, $ch, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($y = 0; $y -lt $ch; $y++) {
        for ($x = 0; $x -lt $cw; $x++) {
            $c = $img.GetPixel($l + $x, $t + $y)
            $lum = [math]::Max($c.R, [math]::Max($c.G, $c.B)) / 255.0
            if ($lum -le $Floor) { $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(0, 0, 0, 0)); continue }
            $a = 1.0
            if ($lum -lt $Ceil) { $a = ($lum - $Floor) / ($Ceil - $Floor) }
            $rr = [math]::Min(255, [int]([math]::Round($c.R / [math]::Max($a, 0.001))))
            $gg = [math]::Min(255, [int]([math]::Round($c.G / [math]::Max($a, 0.001))))
            $bb = [math]::Min(255, [int]([math]::Round($c.B / [math]::Max($a, 0.001))))
            $bmp.SetPixel($x, $y, [System.Drawing.Color]::FromArgb([int]([math]::Round($a * 255)), $rr, $gg, $bb))
        }
    }
    return @{ Bitmap = $bmp; Left = $l; Top = $t; Right = $r; Bottom = $bt }
}

# --- 2. Рамка поляроида -> polaroid_frame.png, ищем окно под фото (прозрачная область от центра)
$frame = Get-Block $regions[0][0] $regions[0][1]
$fb = $frame.Bitmap
$fw = [int]$fb.Width
$fh = [int]$fb.Height
$fb.Save((Join-Path $destDir "polaroid_frame.png"), [System.Drawing.Imaging.ImageFormat]::Png)
"  polaroid_frame.png : ${fw}x${fh}"

$visited = New-Object 'bool[,]' $fw, $fh
$stack = New-Object 'System.Collections.Generic.Stack[int]'
$stack.Push([int](($fh / 2) * $fw + ($fw / 2)))
$hx0 = 99999; $hy0 = 99999; $hx1 = -1; $hy1 = -1
while ($stack.Count -gt 0) {
    $id = $stack.Pop()
    $x = [int]($id % $fw)
    $y = [int](($id - $x) / $fw)
    if ($x -lt 0 -or $x -ge $fw -or $y -lt 0 -or $y -ge $fh) { continue }
    if ($visited[$x, $y]) { continue }
    if ($fb.GetPixel($x, $y).A -gt 40) { continue }
    $visited[$x, $y] = $true
    if ($x -lt $hx0) { $hx0 = $x }
    if ($x -gt $hx1) { $hx1 = $x }
    if ($y -lt $hy0) { $hy0 = $y }
    if ($y -gt $hy1) { $hy1 = $y }
    $stack.Push([int]($y * $fw + ($x + 1)))
    $stack.Push([int]($y * $fw + ($x - 1)))
    $stack.Push([int](($y + 1) * $fw + $x))
    $stack.Push([int](($y - 1) * $fw + $x))
}
"  окно: пиксели x $hx0..$hx1  y $hy0..$hy1"
"  окно: доли X {0:N4}..{1:N4}  Y {2:N4}..{3:N4}" -f ($hx0 / $fw), (($hx1 + 1) / $fw), ($hy0 / $fh), (($hy1 + 1) / $fh)
$fb.Dispose()

# --- 3. Записка -> health_note.png: красный рукописный текст вычищаем, штамп-сердце (тёмный) остаётся
$note = Get-Block $regions[1][0] $regions[1][1]
$nb = $note.Bitmap
$nw = [int]$nb.Width
$nh = [int]$nb.Height
# С -KeepNoteText надпись остаётся ровно как в листе, чистка красного не выполняется.
if (-not $KeepNoteText) {
$mask = New-Object 'bool[,]' $nw, $nh
$redCount = 0
for ($y = 0; $y -lt $nh; $y++) {
    for ($x = 0; $x -lt $nw; $x++) {
        $c = $nb.GetPixel($x, $y)
        if ($c.A -lt 40) { continue }
        if (($c.R - $c.G -gt 14) -and ($c.R - $c.B -gt 14)) { $mask[$x, $y] = $true; $redCount++ }
    }
}
"  красных пикселей: $redCount"

# Расширяем маску на 2 px, чтобы убрать розовую кайму антиалиасинга
$grown = New-Object 'bool[,]' $nw, $nh
$grownCount = 0
for ($y = 0; $y -lt $nh; $y++) {
    for ($x = 0; $x -lt $nw; $x++) {
        if (-not $mask[$x, $y]) { continue }
        for ($dy = -2; $dy -le 2; $dy++) {
            for ($dx = -2; $dx -le 2; $dx++) {
                $nx = $x + $dx
                $ny = $y + $dy
                if ($nx -ge 0 -and $nx -lt $nw -and $ny -ge 0 -and $ny -lt $nh) {
                    if (-not $grown[$nx, $ny]) { $grown[$nx, $ny] = $true; $grownCount++ }
                }
            }
        }
    }
}
"  маска после расширения: $grownCount"

# Замена: горизонтальная интерполяция между чистыми пикселями строки + мелкое зерно бумаги
$rand = New-Object System.Random(1234)
for ($y = 0; $y -lt $nh; $y++) {
    $x = 0
    while ($x -lt $nw) {
        if (-not $grown[$x, $y]) { $x++; continue }
        $start = $x
        while ($x -lt $nw -and $grown[$x, $y]) { $x++ }
        $end = $x - 1
        $lc = $null
        $rc = $null
        if ($start -gt 0) { $lc = $nb.GetPixel($start - 1, $y) }
        if ($end -lt ($nw - 1)) { $rc = $nb.GetPixel($end + 1, $y) }
        if ($null -eq $lc) { $lc = $rc }
        if ($null -eq $rc) { $rc = $lc }
        if ($null -eq $lc) { continue }
        $span = $end - $start + 2
        for ($i = 0; $i -lt ($end - $start + 1); $i++) {
            $t = ($i + 1) / $span
            $n = $rand.Next(-3, 4)
            $r = [int]($lc.R + ($rc.R - $lc.R) * $t) + $n
            $g = [int]($lc.G + ($rc.G - $lc.G) * $t) + $n
            $b = [int]($lc.B + ($rc.B - $lc.B) * $t) + $n
            if ($r -lt 0) { $r = 0 }; if ($r -gt 255) { $r = 255 }
            if ($g -lt 0) { $g = 0 }; if ($g -gt 255) { $g = 255 }
            if ($b -lt 0) { $b = 0 }; if ($b -gt 255) { $b = 255 }
            $a = [math]::Max($lc.A, $rc.A)
            $nb.SetPixel($start + $i, $y, [System.Drawing.Color]::FromArgb($a, $r, $g, $b))
        }
    }
}
}
$nb.Save((Join-Path $destDir "health_note.png"), [System.Drawing.Imaging.ImageFormat]::Png)
"  health_note.png : ${nw}x${nh}"
$nb.Dispose()
$img.Dispose()
"OK: $OutDir"
