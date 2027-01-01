# Original vector artwork. Run with PowerShell 7 on Windows.
param([switch]$Preview)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName WindowsBase
Add-Type -AssemblyName PresentationCore
$dest=Join-Path $PSScriptRoot '../../HSK_Fungoponics/Textures/Things/HSKFungi'
[void][IO.Directory]::CreateDirectory($dest)
$ink='1B110E'
$brushes=@{}
function Get-Paint($color) {
    if (!$color) { return $null }
    if (!$brushes.ContainsKey($color)) {
        $brushes[$color]=[Windows.Media.BrushConverter]::new().ConvertFromString("#$color")
    }
    return $brushes[$color]
}
function Get-Outline($width,$line) {
    if (!$width) { return $null }
    $pen=[Windows.Media.Pen]::new((Get-Paint $line), $width)
    $pen.LineJoin=$pen.StartLineCap=$pen.EndLineCap='Round'
    return $pen
}
function Draw-Path($fill,$points,$width=0,$line=$ink) {
    $canvas.DrawGeometry((Get-Paint $fill),(Get-Outline $width $line),[Windows.Media.Geometry]::Parse($points))
}
function Draw-Oval($fill,$x,$y,$rx,$ry,$width=0,$line=$ink) {
    $canvas.DrawEllipse((Get-Paint $fill),(Get-Outline $width $line),[Windows.Point]::new($x,$y),$rx,$ry)
}
function Draw-Mushroom($x,$y,$size,$angle,$color,$shine) {
    $canvas.PushTransform([Windows.Media.TranslateTransform]::new($x,$y))
    $canvas.PushTransform([Windows.Media.RotateTransform]::new($angle))
    $canvas.PushTransform([Windows.Media.ScaleTransform]::new($size,$size))
    Draw-Oval '372019' 2 0 23 7
    Draw-Path 'D9C59E' 'M-8 -27 Q-7 -16 -12 -6 C-14 3 12 4 11 -4 Q8 -17 9 -26 Z' 4
    Draw-Path '9C734E' 'M-8 -24 L8 -24 9 -6 Q4 -3 0 -4 L-2 -15 -9 -17 Z'
    Draw-Path '835037' 'M-25 -25 Q-18 -9 5 -11 Q20 -12 23 -26 Z' 4
    Draw-Path $color 'M-27 -25 C-28 -38 -16 -51 -3 -51 Q17 -53 25 -34 C32 -20 20 -17 -2 -17 Q-27 -17 -27 -25 Z' 4.5
    Draw-Path $shine 'M-22 -28 Q-16 -46 1 -46 Q6 -46 7 -43 Q-7 -42 -15 -29 Z'
    Draw-Path '553B180A' 'M-22 -23 Q13 -21 16 -40 Q24 -32 23 -25 Q18 -16 -22 -23 Z'
    $canvas.Pop(); $canvas.Pop(); $canvas.Pop()
}
function Draw-Tray($top,$number) {
    $canvas.PushTransform([Windows.Media.TranslateTransform]::new(0,$top))
    Draw-Path 'AC7952' 'M22 0 L234 0 242 68 14 68 Z' 5
    Draw-Path '3D2B20' 'M40 1 H216 L222 53 H34 Z' 4
    Draw-Path '624437' 'M38 43 L45 25 61 19 75 23 99 14 127 21 148 18 174 23 192 14 213 27 219 52 38 52 Z'
    Draw-Path '342119' 'M35 46 L52 40 62 45 93 39 103 43 139 39 155 44 185 40 206 42 220 35 221 52 35 52 Z'
    Draw-Path 'E0B57A' 'M25 2 H34 L29 45 20 48 Z M222 2 H229 L235 44 227 47 Z'
    foreach($x in 52,94,144,189) {
        Draw-Oval '281A15' $x 29 6 4
        Draw-Oval '93674B' $x 26 5 3
        Draw-Oval 'B28863' ($x+12) 36 3 2
    }
    if ($number -eq 1) {
        Draw-Mushroom 76 48 1.12 -11 'EBC98A' 'FFF1C2'
        Draw-Mushroom 111 51 0.69 12 'C07A42' 'F2B761'
        Draw-Mushroom 166 48 0.94 10 'D89655' 'FFDB94'
        Draw-Mushroom 195 52 0.56 14 'EFD29B' 'FFF4D2'
    } elseif ($number -eq 2) {
        Draw-Mushroom 68 47 0.67 -7 'C58C57' 'FFE1A8'
        Draw-Mushroom 137 47 1.06 9 'EAD5A8' 'FFF2D7'
        Draw-Mushroom 108 51 0.62 -16 'DDA55C' 'FFDD99'
        Draw-Mushroom 188 52 0.78 -6 'D19D68' 'FFDB9E'
    } else {
        Draw-Mushroom 91 47 0.95 11 'D89752' 'FFE9A7'
        Draw-Mushroom 63 50 0.68 -13 'EAD3AB' 'FFF1CA'
        Draw-Mushroom 168 48 1.08 -13 'EBC48B' 'FFF2C7'
        Draw-Mushroom 195 51 0.61 18 'CC854E' 'FFD994'
    }
    Draw-Path '96623A' 'M20 47 H236 L238 69 H18 Z' 5
    Draw-Path 'D1A06A' 'M22 49 H234 V55 H22 Z'
    Draw-Path '653C28' 'M26 64 H226 V67 H26 Z'
    Draw-Path '5B321F' 'M54 61 L90 58 110 61 Z M137 56 L180 58 200 56 Z'
    foreach ($x in 45,211) {Draw-Oval '423323' $x 59 4 4; Draw-Oval 'CEBD95' ($x-0.8) 58 2.3 2.3}
    $canvas.Pop()
}
function Draw-Rack {
    Draw-Path '483123' 'M21 13 L235 13 249 232 7 232 Z' 6
    Draw-Path 'AE7850' 'M22 13 H234 V25 H22 Z' 5
    Draw-Path 'D6A97D' 'M24 15 H233 V19 H24 Z'
    Draw-Tray 24 1
    Draw-Tray 96 2
    Draw-Tray 168 3
    foreach ($right in $false,$true) {
        if ($right) {$canvas.PushTransform([Windows.Media.MatrixTransform]::new(-1,0,0,1,256,0))}
        Draw-Path '895735' 'M20 12 H37 L27 244 H7 Z' 5
        Draw-Path 'B7804F' 'M21 25 H32 L18 240 H10 Z'
        Draw-Path 'EFBE81' 'M22 26 H27 L15 218 11 219 Z'
        Draw-Path 'D9A671' 'M18 10 H38 V28 H17 Z' 5
        Draw-Path '774D31' 'M23 18 H33 V23 H23 Z'
        foreach ($y in 76,148,220) {
            $canvas.PushTransform([Windows.Media.TranslateTransform]::new((76-$y)/18,$y))
            Draw-Path '554F42' 'M15 0 H33 L32 17 H14 Z' 3
            Draw-Path 'A7A18D' 'M17 2 H31 V6 H17 Z'
            Draw-Oval 'CAC1A7' 24 9 3.8 3.8 2
            $canvas.Pop()
        }
        if ($right) {$canvas.Pop()}
    }
}
function Draw-Mycelium {
    Draw-Path '503A2D' 'M16 57 L23 47 37 39 53 34 66 29 85 34 107 42 116 52 118 72 112 77 113 86 103 94 93 94 82 104 70 102 59 107 46 99 33 98 12 86 13 79 9 69 Z' 4.5
    Draw-Path '78583F' 'M13 68 L23 49 58 36 87 36 109 50 113 64 68 88 41 82 Z'
    Draw-Path 'AA825B' 'M16 61 L23 48 49 34 73 32 92 37 110 46 114 55 95 64 82 65 64 75 51 70 36 68 Z'
    Draw-Path '352419' 'M68 78 L90 69 102 70 114 61 114 71 106 75 110 84 99 91 94 87 86 97 71 99 Z'
    Draw-Path '503324' 'M12 67 L28 71 46 79 50 74 61 81 62 98 48 91 39 94 38 84 18 78 Z'
    Draw-Path '795136' 'M24 58 L53 44 61 49 80 46 100 51 77 60 59 67 Z'
    Draw-Path '' 'M21 55 L40 56 57 64 82 52 105 53 M31 44 L40 56 32 70 34 79 M57 64 L54 79 44 84 M54 79 L61 86 60 96 M82 52 L92 65 88 76 91 81 M89 74 L105 68 M59 62 L62 45 79 39' 3.6 'F7E5BC'
    Draw-Path '' 'M54 80 L68 73 81 75 M41 56 L55 49 M28 75 L19 75 M90 63 L104 59 M65 86 L78 85 87 93 M88 77 L79 85 78 90 M29 82 L43 88 45 94' 2.2 'DABF94'
    Draw-Mushroom 57 51 0.69 -12 'F6E6BC' 'FFFFF6'
    Draw-Mushroom 77 54 0.47 18 'E3CEA3' 'FFFFEF'
}
function Export-Icon($name,$size,$geometrySize) {
    $visual=[Windows.Media.DrawingVisual]::new()
    $canvas=$visual.RenderOpen()
    $scale=$size/$geometrySize
    $canvas.PushTransform([Windows.Media.ScaleTransform]::new($scale,$scale))
    if ($name -eq 'Rack') { Draw-Rack } else { Draw-Mycelium }
    $canvas.Pop(); $canvas.Close()
    $target=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $target.Render($visual)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($target))
    $file=if ($Preview) { Join-Path $env:TEMP "HSKFungi-$name-$size.png" } else { Join-Path $dest "$name.png" }
    $handle=[IO.File]::Create($file)
    try { $png.Save($handle) } finally { $handle.Dispose() }
    $file
}
if ($Preview) {
    Export-Icon Rack 52 256
    Export-Icon Mycelium 32 128
} else {
    Export-Icon Rack 256 256
    Export-Icon Mycelium 128 128
}
