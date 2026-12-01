param(
    [string]$Output = 'src/EquipmentMan.App/app.ico'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $margin = [math]::Max(1, [int]($size * 0.06))
    $bg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(28, 28, 30))
    $g.FillEllipse($bg, $margin, $margin, $size - $margin * 2, $size - $margin * 2)

    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(96, 205, 255)), ([float]($size * 0.08))
    $g.DrawArc($pen, $size * 0.18, $size * 0.18, $size * 0.64, $size * 0.64, -55, 290)

    if ($size -ge 32) {
        $fontSize = [float]($size * 0.42)
        $font = New-Object System.Drawing.Font 'Segoe UI', $fontSize, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
        $fmt = New-Object System.Drawing.StringFormat
        $fmt.Alignment = [System.Drawing.StringAlignment]::Center
        $fmt.LineAlignment = [System.Drawing.StringAlignment]::Center
        $g.DrawString('B', $font, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF 0, 0, $size, $size), $fmt)
        $font.Dispose(); $fmt.Dispose()
    }

    $g.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 64, 128, 256)
$images = @()
foreach ($size in $sizes) {
    $bmp = New-IconBitmap $size
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += , @{ Size = $size; Data = $ms.ToArray() }
    $ms.Dispose()
    $bmp.Dispose()
}

$dir = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter $dir
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$images.Count)

$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
    $dim = if ($image.Size -ge 256) { 0 } else { $image.Size }
    $writer.Write([byte]$dim)
    $writer.Write([byte]$dim)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$image.Data.Length)
    $writer.Write([uint32]$offset)
    $offset += $image.Data.Length
}

foreach ($image in $images) {
    $writer.Write($image.Data)
}

$writer.Flush()
$bytes = $dir.ToArray()
$writer.Dispose(); $dir.Dispose()

$target = Join-Path (Split-Path -Parent $PSScriptRoot) $Output
[System.IO.File]::WriteAllBytes($target, $bytes)
Write-Host "生成图标: $target ($([math]::Round($bytes.Length / 1KB, 1)) KB)" -ForegroundColor Green
