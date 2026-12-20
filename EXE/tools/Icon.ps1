# Build a multi-resolution >_ icon from simple vector strokes for the Windows shell.
param([string]$Path)
Add-Type -AssemblyName System.Drawing
$frames = foreach ($size in 16,24,32,48,64,128,256) {
    $bmp = [System.Drawing.Bitmap]::new($size,$size)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform(($size/32),($size/32))
    $tile = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $tile.AddArc(1,1,8,8,180,90)
    $tile.AddArc(23,1,8,8,270,90)
    $tile.AddArc(23,23,8,8,0,90)
    $tile.AddArc(1,23,8,8,90,90)
    $tile.CloseFigure()
    $g.FillPath([System.Drawing.Brushes]::Black,$tile)
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(80,255,88),2.6)
    $g.DrawLines($pen,[System.Drawing.Point[]]@([System.Drawing.Point]::new(7,8),[System.Drawing.Point]::new(15,15),[System.Drawing.Point]::new(7,22)))
    $g.DrawLine($pen,16,23,26,23)
    $mem = [System.IO.MemoryStream]::new()
    $bmp.Save($mem,[System.Drawing.Imaging.ImageFormat]::Png)
    [PSCustomObject]@{ Size=$size; Bytes=$mem.ToArray() }
    $pen.Dispose(); $mem.Dispose(); $tile.Dispose(); $g.Dispose(); $bmp.Dispose()
}
$writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create($Path))
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$frames.Count)
    $offset = 6+16*$frames.Count
    foreach ($frame in $frames) {
        $writer.Write([byte]($frame.Size%256)); $writer.Write([byte]($frame.Size%256))
        $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([int]$frame.Bytes.Length); $writer.Write([int]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame.Bytes) }
} finally { $writer.Dispose() }
