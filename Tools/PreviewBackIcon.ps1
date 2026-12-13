# Собирает превью иконки ESC в игровом размере (48 px) на тёмном фоне:
# слева — как есть (белый круг), справа — с тинтом UiTheme.TextDim (#8C8C8C).
# Нужен, чтобы оценить читаемость надписи до запуска Play Mode.
param(
    [string]$Source = "Assets\Resources\UI\Inventory\back_hint.png",
    [string]$Target = "Assets\Screenshots\icon_check.png"
)

Add-Type -AssemblyName System.Drawing

$canvas = New-Object System.Drawing.Bitmap 420, 110
$g = [System.Drawing.Graphics]::FromImage($canvas)
$g.Clear([System.Drawing.Color]::FromArgb(16, 16, 16))
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

$src = [System.Drawing.Image]::FromFile((Resolve-Path $Source).Path)
$g.DrawImage($src, 24, 31, 48, 48)

# Тинт как у текста «НАЗАД»: множитель по каналам = 0x8C / 255.
$attr = New-Object System.Drawing.Imaging.ImageAttributes
$matrix = New-Object System.Drawing.Imaging.ColorMatrix
$k = 140.0 / 255.0
$matrix.Matrix00 = $k
$matrix.Matrix11 = $k
$matrix.Matrix22 = $k
$attr.SetColorMatrix($matrix)
$rect = New-Object System.Drawing.Rectangle 152, 31, 48, 48
$g.DrawImage($src, $rect, 0, 0, $src.Width, $src.Height, [System.Drawing.GraphicsUnit]::Pixel, $attr)

$font = New-Object System.Drawing.Font -ArgumentList "Arial", 7
$g.DrawString("white", $font, [System.Drawing.Brushes]::Gray, 24.0, 12.0)
$g.DrawString("tint 8C8C8C", $font, [System.Drawing.Brushes]::Gray, 152.0, 12.0)

$g.Dispose()
$font.Dispose()
$src.Dispose()
$canvas.Save((Join-Path (Get-Location) $Target), [System.Drawing.Imaging.ImageFormat]::Png)
$canvas.Dispose()
Write-Output "OK -> $Target"
