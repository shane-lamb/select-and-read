# Exercise the tray's pre-OCR blank check on the same Notepad text with a one-pixel
# change in drag height. The old 8x8 grid missed every glyph at height 146.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$source = [Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'windows-ui-text.png'))
$path = Join-Path $env:TEMP ('sar-' + [guid]::NewGuid() + '.png')
# Merge stderr in cmd, not in Windows PowerShell where stderr becomes an ErrorRecord.
$probe = '""{0}\SelectAndRead.exe" --ocr-file "{1}" 2>&1"' -f $PSScriptRoot, $path
try {
    $failed = $false
    foreach ($height in 145, 146, 147) {
        $rect = [Drawing.Rectangle]::new(23, 82, 960, $height)
        $crop = $source.Clone($rect, [Drawing.Imaging.PixelFormat]::Format32bppRgb)
        try { $crop.Save($path, [Drawing.Imaging.ImageFormat]::Png) }
        finally { $crop.Dispose() }
        $output = cmd /d /s /c $probe
        Write-Output "height $height : $output"
        if ($LASTEXITCODE -ne 0 -or $output -notcontains '[blank: False]') { $failed = $true }
    }

    $black = [Drawing.Bitmap]::new(301, 57, [Drawing.Imaging.PixelFormat]::Format32bppRgb)
    try { $black.Save($path, [Drawing.Imaging.ImageFormat]::Png) }
    finally { $black.Dispose() }
    $output = cmd /d /s /c $probe
    Write-Output "solid black : $output"
    if ($output -notcontains '[blank: True]') { $failed = $true }
    if ($failed) { throw 'Capture blank check failed.' }
}
finally {
    $source.Dispose()
    Remove-Item $path -ErrorAction SilentlyContinue
}
