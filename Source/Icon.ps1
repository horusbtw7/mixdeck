Add-Type -AssemblyName System.Drawing
$images=@()
foreach($size in @(16,24,32,48,64,128,256)){
    $bitmap=New-Object System.Drawing.Bitmap($size,$size)
    $g=[System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode='AntiAlias'
    $g.ScaleTransform($size/256.0,$size/256.0)
    $rect=New-Object Drawing.Rectangle(0,0,256,256)
    $gradient=New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect,[Drawing.Color]::FromArgb(47,50,52),[Drawing.Color]::FromArgb(4,5,6),45.0)
    $p=New-Object System.Drawing.Drawing2D.GraphicsPath
    foreach($corner in @(@(4,4,180),@(124,4,270),@(124,124,0),@(4,124,90))) {
        $p.AddArc($corner[0],$corner[1],128,128,$corner[2],90)
    }
    $p.CloseFigure()
    $g.FillPath($gradient,$p)
    $silver=New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect,[Drawing.Color]::White,[Drawing.Color]::FromArgb(160,168,174),85.0)
    foreach($x in @(23,84,145)){
        $points=[Drawing.Point[]]@([Drawing.Point]::new($x,193),[Drawing.Point]::new(($x+42),63),[Drawing.Point]::new(($x+86),63),[Drawing.Point]::new(($x+44),193))
        $g.FillPolygon($silver,$points)
    }
    $mem=New-Object IO.MemoryStream
    $bitmap.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
    $images+=@([pscustomobject]@{size=$size%256;bytes=$mem.ToArray()})
    $mem.Dispose()
    $silver.Dispose()
    $gradient.Dispose()
    $p.Dispose()
    $g.Dispose()
    $bitmap.Dispose()
}
$writer=New-Object IO.BinaryWriter([IO.File]::Create((Join-Path $PSScriptRoot 'Mixdeck.ico')))
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$images.Count)
$offset=6+16*$images.Count
foreach($img in $images){
    $writer.Write([byte]$img.size)
    $writer.Write([byte]$img.size)
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$img.bytes.Length)
    $writer.Write([uint32]$offset)
    $offset+=$img.bytes.Length
}
foreach($img in $images){$writer.Write($img.bytes)}
$writer.Close()
