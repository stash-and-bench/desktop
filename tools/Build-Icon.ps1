# Rebuild the PNG and seven-frame Windows ICO from the editable rectangle-based SVG.
# Windows PowerShell / PowerShell on Windows; no additional packages required.
param([string]$AssetDirectory = (Join-Path $PSScriptRoot '../src/StashAndBench.Desktop/Assets'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$AssetDirectory = [IO.Path]::GetFullPath($AssetDirectory)
[xml]$svg = Get-Content -LiteralPath (Join-Path $AssetDirectory 'app-icon.svg') -Raw

function Render-Icon([int]$Size) {
    $sampleSize = $Size * 4
    $canvas = [Drawing.Bitmap]::new($sampleSize, $sampleSize)
    $graphics = [Drawing.Graphics]::FromImage($canvas)
    try {
        $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.ScaleTransform($sampleSize / 256.0, $sampleSize / 256.0)
        foreach ($rect in $svg.svg.rect) {
            [single]$x = $rect.x; [single]$y = $rect.y
            [single]$w = $rect.width; [single]$h = $rect.height
            [single]$d = 2 * [single]$rect.rx
            $shape = [Drawing.Drawing2D.GraphicsPath]::new()
            $brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($rect.fill))
            try {
                $shape.AddArc($x, $y, $d, $d, 180, 90)
                $shape.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
                $shape.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
                $shape.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
                $shape.CloseFigure()
                $graphics.FillPath($brush, $shape)
                if ($rect.stroke) {
                    $pen = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($rect.stroke), [single]$rect.'stroke-width')
                    try { $graphics.DrawPath($pen, $shape) } finally { $pen.Dispose() }
                }
            } finally { $brush.Dispose(); $shape.Dispose() }
        }
        $result = [Drawing.Bitmap]::new($Size, $Size)
        $output = [Drawing.Graphics]::FromImage($result)
        try {
            $output.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $output.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $output.DrawImage($canvas, 0, 0, $Size, $Size)
        } finally { $output.Dispose() }
        return $result
    } finally { $graphics.Dispose(); $canvas.Dispose() }
}

$source = Render-Icon 1024
try { $source.Save((Join-Path $AssetDirectory 'app-icon.png'), [Drawing.Imaging.ImageFormat]::Png) }
finally { $source.Dispose() }
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = foreach ($size in $sizes) {
    $bitmap = Render-Icon $size
    $stream = [IO.MemoryStream]::new()
    try {
        $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
        ,$stream.ToArray()
    } finally { $stream.Dispose(); $bitmap.Dispose() }
}
$file = [IO.File]::Create((Join-Path $AssetDirectory 'app-icon.ico'))
$writer = [IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    [uint32]$offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
        $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$i].Length); $writer.Write($offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
} finally { $writer.Dispose(); $file.Dispose() }
Write-Output "Generated app-icon.png (1024px) and app-icon.ico ($($sizes -join ', ')px)."
