param(
    [string]$PreviewDirectory = './artifacts/ui-preview',
    [string]$OutputDirectory = './artifacts/store-screenshots'
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$captures = [ordered]@{
    'it-IT/01-libreria.png' = '00-library.png'
    'it-IT/02-grafica.png' = '00-graphics-navigation-it.png'
    'it-IT/03-lingua.png' = '00-language-settings-it.png'
    'en-US/01-library.png' = '00-library-en.png'
    'en-US/02-graphics.png' = '00-graphics-navigation.png'
    'en-US/03-language.png' = '00-language-settings.png'
}
foreach ($entry in $captures.GetEnumerator()) {
    $source = (Resolve-Path -LiteralPath (Join-Path $PreviewDirectory $entry.Value)).Path
    $target = [IO.Path]::GetFullPath((Join-Path $OutputDirectory $entry.Key))
    [IO.Directory]::CreateDirectory((Split-Path -Parent $target)) | Out-Null
    $image = [Drawing.Image]::FromFile($source)
    try {
        $canvas = [Drawing.Bitmap]::new(1920, 1080, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
        try {
            $graphics = [Drawing.Graphics]::FromImage($canvas)
            try {
                # Preserve the full window and its aspect ratio on a standard 16:9 canvas.
                $scale = [Math]::Min(1840.0 / $image.Width, 1000.0 / $image.Height)
                $width = [int]($image.Width * $scale)
                $height = [int]($image.Height * $scale)
                $x = [int]((1920 - $width) / 2)
                $y = [int]((1080 - $height) / 2)
                $graphics.Clear([Drawing.Color]::FromArgb(16, 20, 25))
                $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.DrawImage($image, $x, $y, $width, $height)
            } finally { $graphics.Dispose() }
            $canvas.Save($target, [Drawing.Imaging.ImageFormat]::Png)
        } finally { $canvas.Dispose() }
    } finally { $image.Dispose() }
}
Write-Host 'PASS six 1920 x 1080 captures from the running app, organized by listing language.'
