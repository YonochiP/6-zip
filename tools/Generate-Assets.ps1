# Generates all 6Zip icon/tile/splash assets deterministically using System.Drawing.
# Usage: pwsh -File tools/Generate-Assets.ps1
param(
    [string]$AssetsDirectory = (Join-Path $PSScriptRoot '..\src\SixZip.App\Assets')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path $AssetsDirectory | Out-Null

function New-RoundedRectPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Initialize-Graphics([System.Drawing.Graphics]$g) {
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
}

function Draw-Badge([System.Drawing.Graphics]$g, [single]$x, [single]$y, [single]$size) {
    $radius = $size * 0.22
    $path = New-RoundedRectPath $x $y $size $size $radius
    $rect = New-Object System.Drawing.RectangleF($x, $y, $size, $size)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 37, 99, 235),
        [System.Drawing.Color]::FromArgb(255, 6, 182, 212),
        45.0)
    $g.FillPath($brush, $path)
    $brush.Dispose()

    # Glass highlight at the top.
    $hlPath = New-RoundedRectPath ($x + $size * 0.08) ($y + $size * 0.08) ($size * 0.84) ($size * 0.36) ($size * 0.15)
    $hlBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(40, 255, 255, 255))
    $g.FillPath($hlBrush, $hlPath)
    $hlBrush.Dispose()
    $hlPath.Dispose()

    # Thin light border.
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(70, 255, 255, 255), [single][Math]::Max(1.0, $size * 0.012))
    $g.DrawPath($borderPen, $path)
    $borderPen.Dispose()

    # "6Z" wordmark.
    $font = New-Object System.Drawing.Font('Segoe UI', [single]($size * 0.44), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $format = New-Object System.Drawing.StringFormat
    $format.Alignment = [System.Drawing.StringAlignment]::Center
    $format.LineAlignment = [System.Drawing.StringAlignment]::Center
    $textRect = New-Object System.Drawing.RectangleF($x, [single]($y + $size * 0.015), $size, $size)
    $g.DrawString('6Z', $font, [System.Drawing.Brushes]::White, $textRect, $format)
    $font.Dispose()
    $format.Dispose()
    $path.Dispose()
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    Initialize-Graphics $g
    $g.Clear([System.Drawing.Color]::Transparent)
    $pad = [single][Math]::Max(0.0, $size * 0.035)
    Draw-Badge $g $pad $pad ([single]($size - 2 * $pad))
    $g.Dispose()
    return $bmp
}

function Save-Icon([int]$size, [string]$fileName) {
    $bmp = New-IconBitmap $size
    $path = Join-Path $AssetsDirectory $fileName
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "  $fileName ($size x $size)"
}

function New-WideTileBitmap([int]$width, [int]$height) {
    $bmp = New-Object System.Drawing.Bitmap($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    Initialize-Graphics $g
    $rect = New-Object System.Drawing.RectangleF(0, 0, $width, $height)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 10, 18, 38),
        [System.Drawing.Color]::FromArgb(255, 15, 42, 82),
        30.0)
    $g.FillRectangle($bg, $rect)
    $bg.Dispose()

    $glow = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(35, 56, 189, 248))
    $g.FillEllipse($glow, [single]($width * 0.55), [single](-$height * 0.4), [single]($width * 0.7), [single]($width * 0.7))
    $glow.Dispose()

    $badgeSize = [single]($height * 0.6)
    Draw-Badge $g ([single]($width * 0.07)) ([single](($height - $badgeSize) / 2)) $badgeSize

    $titleFont = New-Object System.Drawing.Font('Segoe UI', [single]($height * 0.26), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $subFont = New-Object System.Drawing.Font('Microsoft YaHei UI', [single]($height * 0.095), [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $textX = [single]($width * 0.07 + $badgeSize + $width * 0.045)
    $g.DrawString('6Zip', $titleFont, [System.Drawing.Brushes]::White, $textX, [single]($height * 0.27))
    $subBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(210, 191, 219, 254))
    $g.DrawString('压缩包浏览与解压', $subFont, $subBrush, [single]($textX + 2), [single]($height * 0.57))
    $subBrush.Dispose()
    $titleFont.Dispose()
    $subFont.Dispose()
    $g.Dispose()
    return $bmp
}

function New-SplashBitmap([int]$width, [int]$height) {
    $bmp = New-Object System.Drawing.Bitmap($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    Initialize-Graphics $g
    $g.Clear([System.Drawing.Color]::Transparent)

    $badgeSize = [single]($height * 0.42)
    $badgeX = [single](($width - $badgeSize) / 2)
    $badgeY = [single]($height * 0.16)
    Draw-Badge $g $badgeX $badgeY $badgeSize

    $font = New-Object System.Drawing.Font('Segoe UI', [single]($height * 0.14), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $format = New-Object System.Drawing.StringFormat
    $format.Alignment = [System.Drawing.StringAlignment]::Center
    $format.LineAlignment = [System.Drawing.StringAlignment]::Near
    $textRect = New-Object System.Drawing.RectangleF(0, [single]($height * 0.63), $width, [single]($height * 0.25))
    $g.DrawString('6Zip', $font, [System.Drawing.Brushes]::White, $textRect, $format)
    $font.Dispose()
    $format.Dispose()
    $g.Dispose()
    return $bmp
}

Write-Host 'Generating 6Zip assets...'

# Main app logo (Home page, title bar, About).
$logo = New-IconBitmap 256
$logo.Save((Join-Path $AssetsDirectory 'AppLogo.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$logo.Dispose()

# Square logos at multiple scales.
Save-Icon 44 'Square44x44Logo.png'
Save-Icon 88 'Square44x44Logo.scale-200.png'
Save-Icon 176 'Square44x44Logo.scale-400.png'
Save-Icon 24 'Square44x44Logo.targetsize-24_altform-unplated.png'
Save-Icon 48 'Square44x44Logo.targetsize-48_altform-lightunplated.png'
Save-Icon 48 'Square44x44Logo.targetsize-48_altform-unplated.png'

Save-Icon 150 'Square150x150Logo.png'
Save-Icon 300 'Square150x150Logo.scale-200.png'

Save-Icon 71 'Square71x71Logo.png'
Save-Icon 142 'Square71x71Logo.scale-200.png'

Save-Icon 310 'Square310x310Logo.png'
Save-Icon 620 'Square310x310Logo.scale-200.png'

Save-Icon 50 'StoreLogo.png'
Save-Icon 100 'StoreLogo.scale-200.png'

Save-Icon 24 'LockScreenLogo.png'
Save-Icon 48 'LockScreenLogo.scale-200.png'

# Wide tiles.
foreach ($scale in @(1, 2)) {
    $bmp = New-WideTileBitmap (310 * $scale) (150 * $scale)
    $name = if ($scale -eq 1) { 'Wide310x150Logo.png' } else { 'Wide310x150Logo.scale-200.png' }
    $bmp.Save((Join-Path $AssetsDirectory $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "  $name"
}

# Splash screens.
foreach ($scale in @(1, 2)) {
    $bmp = New-SplashBitmap (620 * $scale) (300 * $scale)
    $name = if ($scale -eq 1) { 'SplashScreen.png' } else { 'SplashScreen.scale-200.png' }
    $bmp.Save((Join-Path $AssetsDirectory $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "  $name"
}

# Multi-resolution ICO (PNG frames for all sizes; supported since Windows Vista).
$icoSizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($icoSize in $icoSizes) {
    $bmp = New-IconBitmap $icoSize
    $stream = New-Object System.IO.MemoryStream
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += ,([byte[]]$stream.ToArray())
    $stream.Dispose()
    $bmp.Dispose()
}

$iconPath = Join-Path $AssetsDirectory 'AppIcon.ico'
$fs = [System.IO.File]::Create($iconPath)
$writer = New-Object System.IO.BinaryWriter($fs)
$writer.Write([uint16]0)                 # reserved
$writer.Write([uint16]1)                 # type: icon
$writer.Write([uint16]$icoSizes.Count)   # image count
$offset = 6 + 16 * $icoSizes.Count
for ($i = 0; $i -lt $icoSizes.Count; $i++) {
    $size = $icoSizes[$i]
    $writer.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $writer.Write([byte]($(if ($size -ge 256) { 0 } else { $size })))
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$frames[$i].Length)
    $writer.Write([uint32]$offset)
    $offset += $frames[$i].Length
}
foreach ($frame in $frames) {
    $writer.Write($frame)
}
$writer.Dispose()
$fs.Dispose()
Write-Host "  AppIcon.ico ($($icoSizes -join ', '))"
Write-Host 'Done.'
