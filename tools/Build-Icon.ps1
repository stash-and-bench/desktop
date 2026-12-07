# Rebuild the seven-frame Windows icon from the shared PNG artwork.
# Windows PowerShell / PowerShell on Windows; no additional packages required.
param([string]$AssetDirectory = (Join-Path $PSScriptRoot '../src/StashAndBench.Desktop/Assets'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$AssetDirectory = [IO.Path]::GetFullPath($AssetDirectory)
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$source = [Drawing.Bitmap]::new((Join-Path $AssetDirectory 'app-icon.png'))
try {
    $frames = foreach ($size in $sizes) {
        $bitmap = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        $stream = [IO.MemoryStream]::new()
        try {
            $graphics.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
            $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $graphics.DrawImage($source, 0, 0, $size, $size)
            $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
            ,$stream.ToArray()
        } finally {
            $stream.Dispose()
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
} finally {
    $source.Dispose()
}

$iconPath = Join-Path $AssetDirectory 'app-icon.ico'
$stagedPath = Join-Path $AssetDirectory ([IO.Path]::GetRandomFileName())
$writer = [IO.BinaryWriter]::new([IO.File]::Open($stagedPath, [IO.FileMode]::CreateNew))
try {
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
    } finally {
        $writer.Dispose()
    }
    if ([IO.File]::Exists($iconPath)) {
        [IO.File]::Replace($stagedPath, $iconPath, [System.Management.Automation.Language.NullString]::Value)
    } else {
        [IO.File]::Move($stagedPath, $iconPath)
    }
} finally {
    [IO.File]::Delete($stagedPath)
}
Write-Output "Generated app-icon.ico ($($sizes -join ', ') px) from app-icon.png."
