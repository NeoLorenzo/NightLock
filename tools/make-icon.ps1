# Draws the NightLock icon (a light padlock on a dark tile) and writes
# src/NightLock/nightlock.ico with sizes 16-256.
# Run: powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    $p
}

function Draw-Icon([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $s = $size / 256.0

    # Dark tile with a faint edge
    $tile = New-RoundRect (8*$s) (8*$s) (240*$s) (240*$s) (52*$s)
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(28, 28, 32))), $tile)
    if ($size -ge 32) {
        $g.DrawPath((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(58, 58, 66)), ([Math]::Max(1, 4*$s))), $tile)
    }

    $light = [System.Drawing.Color]::FromArgb(232, 232, 236)

    # Shackle: a thick upside-down U
    $pen = New-Object System.Drawing.Pen $light, (22*$s)
    $shackle = New-Object System.Drawing.Drawing2D.GraphicsPath
    $shackle.AddLine((88*$s), (124*$s), (88*$s), (96*$s))
    $shackle.AddArc((88*$s), (56*$s), (80*$s), (80*$s), 180, 180)
    $shackle.AddLine((168*$s), (96*$s), (168*$s), (124*$s))
    $g.DrawPath($pen, $shackle)

    # Body
    $body = New-RoundRect (64*$s) (116*$s) (128*$s) (100*$s) (18*$s)
    $g.FillPath((New-Object System.Drawing.SolidBrush $light), $body)

    # Keyhole
    if ($size -ge 24) {
        $hole = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(28, 28, 32))
        $g.FillEllipse($hole, (114*$s), (144*$s), (28*$s), (28*$s))
        $g.FillRectangle($hole, (122*$s), (160*$s), (12*$s), (30*$s))
    }
    $g.Dispose()
    $bmp
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
# 32-bit BMP (DIB) entry: header, bottom-up BGRA pixels, then an empty AND mask.
function Get-DibBytes([System.Drawing.Bitmap]$b) {
    $sz = $b.Width
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $ms
    $bw.Write([uint32]40); $bw.Write([int32]$sz); $bw.Write([int32]($sz * 2))
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]0)
    $bw.Write([uint32]($sz * $sz * 4)); $bw.Write([int32]0); $bw.Write([int32]0); $bw.Write([uint32]0); $bw.Write([uint32]0)
    for ($y = $sz - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $sz; $x++) {
            $c = $b.GetPixel($x, $y)
            $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A)
        }
    }
    $maskRow = [int]([Math]::Ceiling($sz / 32.0) * 4)
    $bw.Write((New-Object byte[] ($maskRow * $sz)))
    , $ms.ToArray()   # the comma stops PowerShell unrolling the byte array
}

# Small sizes as BMP (every Windows API reads them), 256 as PNG (keeps the file small).
$pngs = foreach ($sz in $sizes) {
    $b = Draw-Icon $sz
    if ($sz -lt 256) { , (Get-DibBytes $b) }
    else {
        $ms = New-Object System.IO.MemoryStream
        $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        , $ms.ToArray()
    }
}

# ICO file: header, directory, then the images
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($sz % 256)); $w.Write([byte]($sz % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($p in $pngs) { $w.Write($p) }
[System.IO.File]::WriteAllBytes((Join-Path $root 'src\NightLock\nightlock.ico'), $out.ToArray())

"wrote nightlock.ico ($($sizes -join ', '))"
