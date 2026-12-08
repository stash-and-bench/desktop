# Inspect the PE as data; this never launches the app or opens a user catalog.
param(
    [string]$Executable = (Join-Path $PSScriptRoot '../src/StashAndBench.Desktop/bin/Release/net11.0/win-x64/publish/StashAndBench.exe'),
    [string]$PreviewDirectory = (Join-Path $PSScriptRoot '../artifacts/branding')
)
$ErrorActionPreference = 'Stop'
$Executable = [IO.Path]::GetFullPath($Executable)
$PreviewDirectory = [IO.Path]::GetFullPath($PreviewDirectory)
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($Executable)
if ([IO.Path]::GetFileName($Executable) -cne 'StashAndBench.exe' -or
    $info.ProductName -cne 'Stash & Bench' -or $info.FileDescription -cne 'Stash & Bench') {
    throw 'Published filename or product metadata does not match Stash & Bench.'
}
if (Test-Path -LiteralPath (Join-Path ([IO.Path]::GetDirectoryName($Executable)) 'StashAndBench.dll')) {
    throw 'Expected a single-file publish, but found the application DLL beside the executable.'
}
if (Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($Executable)) -Filter 'ModelKitManager*') {
    throw 'Stale pre-rebrand output is present. Preserve it elsewhere and publish into a clean folder.'
}
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class BrandPeResources {
    public delegate bool EnumName(IntPtr module, IntPtr type, IntPtr name, IntPtr param);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
    [DllImport("kernel32.dll")] public static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumResourceNames(IntPtr module, IntPtr type, EnumName callback, IntPtr param);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);
    [DllImport("kernel32.dll")] static extern uint SizeofResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32.dll")] static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32.dll")] static extern IntPtr LockResource(IntPtr resource);
    public static int[] Names(IntPtr module, int type) {
        var names = new List<int>();
        EnumName callback = (m, t, n, p) => { names.Add(n.ToInt32()); return true; };
        if (!EnumResourceNames(module, new IntPtr(type), callback, IntPtr.Zero))
            throw new InvalidOperationException("Icon resources were not found.");
        return names.ToArray();
    }
    public static byte[] Read(IntPtr module, int type, int name) {
        var resource = FindResource(module, new IntPtr(name), new IntPtr(type));
        if (resource == IntPtr.Zero) throw new InvalidOperationException("Missing PE resource.");
        var bytes = new byte[SizeofResource(module, resource)];
        Marshal.Copy(LockResource(LoadResource(module, resource)), bytes, 0, bytes.Length);
        return bytes;
    }
}
'@
Add-Type -AssemblyName System.Drawing
$source = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot '../src/StashAndBench.Desktop/Assets/app-icon.ico'))
$module = [BrandPeResources]::LoadLibraryEx($Executable, [IntPtr]::Zero, 2)
if ($module -eq [IntPtr]::Zero) { throw 'Cannot read published executable resources.' }
[IO.Directory]::CreateDirectory($PreviewDirectory) | Out-Null
$sheet = [Drawing.Bitmap]::new(620, 360)
$graphics = [Drawing.Graphics]::FromImage($sheet)
$font = [Drawing.Font]::new('Segoe UI', 10)
try {
    $graphics.Clear([Drawing.Color]::White)
    $dark = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#171C22'))
    try { $graphics.FillRectangle($dark, 0, 180, 620, 180) } finally { $dark.Dispose() }
    $groupNames = [BrandPeResources]::Names($module, 14)
    if ($groupNames.Count -ne 1) { throw 'Expected one application icon group.' }
    $group = [BrandPeResources]::Read($module, 14, $groupNames[0])
    $count = [BitConverter]::ToUInt16($group, 4)
    $expectedSizes = @(16, 24, 32, 48, 64, 128, 256)
    if ($count -ne $expectedSizes.Count) { throw "Unexpected icon frame count: $count" }
    $x = 12
    for ($i = 0; $i -lt $count; $i++) {
        $entry = 6 + 14 * $i
        $sourceEntry = 6 + 16 * $i
        $size = if ($group[$entry] -eq 0) { 256 } else { [int]$group[$entry] }
        if ($size -ne $expectedSizes[$i] -or $group[$entry + 1] -ne $group[$entry]) { throw 'Incorrect ICO dimensions.' }
        $id = [BitConverter]::ToUInt16($group, $entry + 12)
        $frame = [BrandPeResources]::Read($module, 3, $id)
        $length = [BitConverter]::ToUInt32($source, $sourceEntry + 8)
        $offset = [BitConverter]::ToUInt32($source, $sourceEntry + 12)
        $expected = [byte[]]$source[$offset..($offset + $length - 1)]
        if ([Convert]::ToBase64String($frame) -cne [Convert]::ToBase64String($expected)) { throw "Embedded $size px icon differs from source." }
        $stream = [IO.MemoryStream]::new($frame, $false)
        $bitmap = [Drawing.Bitmap]::new($stream)
        try {
            if ($bitmap.Width -ne $size -or $bitmap.Height -ne $size) { throw 'Invalid decoded frame dimensions.' }
            [IO.File]::WriteAllBytes((Join-Path $PreviewDirectory "published-icon-$size.png"), $frame)
            $displaySize = [Math]::Min($size, 128)
            $graphics.DrawImage($bitmap, $x, 30, $displaySize, $displaySize)
            $graphics.DrawImage($bitmap, $x, 210, $displaySize, $displaySize)
            $graphics.DrawString("$size px", $font, [Drawing.Brushes]::Black, $x, 8)
            $graphics.DrawString("$size px", $font, [Drawing.Brushes]::White, $x, 188)
            $x += [Math]::Max(44, $displaySize + 16)
        } finally { $bitmap.Dispose(); $stream.Dispose() }
    }
    $sheet.Save((Join-Path $PreviewDirectory 'published-icon-sizes.png'), [Drawing.Imaging.ImageFormat]::Png)
} finally {
    $font.Dispose(); $graphics.Dispose(); $sheet.Dispose()
    [BrandPeResources]::FreeLibrary($module) | Out-Null
}
$pe = [IO.File]::ReadAllBytes($Executable)
$peOffset = [BitConverter]::ToInt32($pe, 0x3c)
if ([BitConverter]::ToUInt16($pe, $peOffset + 4) -ne 0x8664) { throw 'Expected Windows x64 executable.' }
Write-Output "Verified $Executable"
Write-Output "Product: $($info.ProductName); description: $($info.FileDescription); x64; seven embedded icon frames match source exactly."
Write-Output "Icon previews: $PreviewDirectory"
