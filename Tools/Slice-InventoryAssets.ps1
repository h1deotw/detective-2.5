# Режет единый лист ассетов инвентаря (поляроид + бумажка) на отдельные PNG со прозрачным фоном.
# Использование: powershell -ExecutionPolicy Bypass -File .\Tools\Slice-InventoryAssets.ps1 -Source "in.png" -OutDir "Assets\UI\Inventory"
param(
    [Parameter(Mandatory = $true)][string]$Source,
    # Куда складывать готовые PNG
    [string]$OutDir = "Assets\UI\Inventory",
    # Ниже этой яркости пиксель считается фоном (0..1)
    [double]$Floor = 0.08,
    # Выше этой яркости пиксель полностью непрозрачный
    [double]$Ceil = 0.30,
    # Сколько подряд пустых колонок считать разделителем между блоками, px
    [int]$Gap = 20,
    [int]$Margin = 4
)

Add-Type -AssemblyName System.Drawing

$srcPath = (Resolve-Path $Source).Path
$src = [System.Drawing.Bitmap]::FromFile($srcPath)
$w = $src.Width
$h = $src.Height

# 1. Карта содержимого: пиксель "непустой", если его яркость выше порога фона
$mask = New-Object 'bool[,]' $w, $h
$colUsed = New-Object 'int[]' $w
for ($y = 0; $y -lt $h; $y++) {
    for ($x = 0; $x -lt $w; $x++) {
        $c = $src.GetPixel($x, $y)
        $lum = [math]::Max($c.R, [math]::Max($c.G, $c.B)) / 255.0
        if ($lum -gt $Floor) {
            $mask[$x, $y] = $true
            $colUsed[$x] = $colUsed[$x] + 1
        }
    }
}

# 2. Ищем вертикальные разрывы между блоками
$regions = @()
$runStart = -1
$empty = 0
for ($x = 0; $x -lt $w; $x++) {
    if ($colUsed[$x] -gt 0) {
        if ($runStart -lt 0) { $runStart = $x }
        $empty = 0
    }
    else {
        if ($runStart -ge 0) {
            $empty++
            if ($empty -ge $Gap) {
                $regions += [pscustomobject]@{ Left = $runStart; Right = $x - $empty }
                $runStart = -1
                $empty = 0
            }
        }
    }
}
if ($runStart -ge 0) { $regions += [pscustomobject]@{ Left = $runStart; Right = $w - 1 } }

"Найдено блоков: $($regions.Count)"
if ($regions.Count -eq 0) { $src.Dispose(); throw "Содержимое не найдено, понизьте -Floor." }

$destDir = Join-Path (Get-Location) $OutDir
if (-not (Test-Path $destDir)) { New-Item -ItemType Directory -Path $destDir -Force | Out-Null }

$i = 0
foreach ($r in $regions) {
    # 3. Вертикальные границы блока
    $top = $h; $bottom = -1
    for ($y = 0; $y -lt $h; $y++) {
        $hit = $false
        for ($x = $r.Left; $x -le $r.Right; $x++) { if ($mask[$x, $y]) { $hit = $true; break } }
        if ($hit) {
            if ($y -lt $top) { $top = $y }
            if ($y -gt $bottom) { $bottom = $y }
        }
    }

    $left = [math]::Max(0, $r.Left - $Margin)
    $right = [math]::Min($w - 1, $r.Right + $Margin)
    $topP = [math]::Max(0, $top - $Margin)
    $bottomP = [math]::Min($h - 1, $bottom + $Margin)
    $cw = $right - $left + 1
    $ch = $bottomP - $topP + 1

    $out = New-Object System.Drawing.Bitmap($cw, $ch, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($y = 0; $y -lt $ch; $y++) {
        for ($x = 0; $x -lt $cw; $x++) {
            $c = $src.GetPixel($left + $x, $topP + $y)
            $lum = [math]::Max($c.R, [math]::Max($c.G, $c.B)) / 255.0
            if ($lum -le $Floor) { $out.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(0, 0, 0, 0)); continue }
            $a = 1.0
            if ($lum -lt $Ceil) { $a = ($lum - $Floor) / ($Ceil - $Floor) }
            # Убираем подмешанный чёрный фон, иначе край темнеет
            $rr = [math]::Min(255, [int]([math]::Round($c.R / [math]::Max($a, 0.001))))
            $gg = [math]::Min(255, [int]([math]::Round($c.G / [math]::Max($a, 0.001))))
            $bb = [math]::Min(255, [int]([math]::Round($c.B / [math]::Max($a, 0.001))))
            $out.SetPixel($x, $y, [System.Drawing.Color]::FromArgb([int]([math]::Round($a * 255)), $rr, $gg, $bb))
        }
    }

    $i++
    $name = "block_{0}.png" -f $i
    $path = Join-Path $destDir $name
    $out.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $out.Dispose()
    "  $name : ${cw}x${ch}  (src $left,$topP .. $right,$bottomP)"
}
$src.Dispose()
"OK: $OutDir"
