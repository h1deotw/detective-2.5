# Превью иконки ESC для подписи «НАЗАД»: старое растровое изображение против новой версии
# (круг рисуется кодом + текст TMP). Показывает 1:1 (40 px) и увеличение x4 без сглаживания,
# чтобы видеть пиксельность. Нужно для сравнения до запуска Play Mode.
param(
    [string]$Source = "Assets/Resources/UI/Inventory/back_hint.png",
    [string]$Target = "Assets/Screenshots/esc_badge_compare.png"
)

Add-Type -AssemblyName System.Drawing

$canvas = New-Object System.Drawing.Bitmap 520, 300
$g = [System.Drawing.Graphics]::FromImage($canvas)
$g.Clear([System.Drawing.Color]::FromArgb(12, 12, 12))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half

# Новый вариант: круг #8C8C8C + жирная надпись почти белым-наоборот (тёмная), как в коде.
$new = New-Object System.Drawing.Bitmap 40, 40
$gn = [System.Drawing.Graphics]::FromImage($new)
$gn.Clear([System.Drawing.Color]::Transparent)
$gn.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$gn.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$gn.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 140, 140, 140))), 0, 0, 40, 40)
$gnft = New-Object System.Drawing.Font -ArgumentList "Arial", 9, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
$fmt = New-Object System.Drawing.StringFormat
$fmt.Alignment = [System.Drawing.StringAlignment]::Center
$fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
$gn.DrawString("ESC", $gnft, (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 15, 15, 15))), (New-Object System.Drawing.RectangleF 0, 0, 40, 40), $fmt)
$gn.Dispose()

$src = [System.Drawing.Image]::FromFile((Resolve-Path $Source).Path)

# 1:1 — старое и новое рядом
$g.DrawImage($src, 30, 40, 40, 40)
$g.DrawImage($new, 130, 40, 40, 40)

# x4 — то же увеличение без сглаживания, видно пиксели
$g.DrawImage($src, 210, 20, 160, 160)
$g.DrawImage($new, 390, 20, 160, 160)
# Надпись «ESC» крупно — проверка чёткости букв
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.DrawImage($new, 210, 200, 160, 160)

$font = New-Object System.Drawing.Font -ArgumentList "Arial", 9
$g.DrawString("was: PNG 40px", $font, [System.Drawing.Brushes]::Gray, 30.0, 200.0)
$g.DrawString("now: code 40px", $font, [System.Drawing.Brushes]::Gray, 130.0, 200.0)
$g.DrawString("x4 sharp", $font, [System.Drawing.Brushes]::Gray, 210.0, 186.0)
$g.DrawString("x4 sharp", $font, [System.Drawing.Brushes]::Gray, 390.0, 186.0)

$g.Dispose()
$font.Dispose()
$src.Dispose()
$canvas.Save((Join-Path (Get-Location) $Target), [System.Drawing.Imaging.ImageFormat]::Png)
$canvas.Dispose()
$new.Dispose()
Write-Output "OK -> $Target"
