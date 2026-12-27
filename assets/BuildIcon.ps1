$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
[xml]$art = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'LumaBeat.svg') -Raw
$brushes = @{}
foreach ($gradient in $art.svg.defs.linearGradient) {
    $brush = [Windows.Media.LinearGradientBrush]::new()
    $brush.StartPoint = [Windows.Point]::new(0,0)
    $brush.EndPoint = [Windows.Point]::new($gradient.x2,$gradient.y2)
    foreach ($stop in $gradient.stop) {
        $brush.GradientStops.Add([Windows.Media.GradientStop]::new($stop.'stop-color',[double]$stop.offset))
    }
    $brushes["url(#$($gradient.id))"] = $brush
}
$sizes = 16,20,24,32,40,48,64,128,256
$stream = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($stream)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$sizes.Count)
$stream.Position = 6 + 16 * $sizes.Count
foreach ($size in $sizes) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size/256,$size/256))
    foreach ($shape in $art.svg.path) {
        $paint = $brushes[$shape.fill]
        if (!$paint) { $paint = [Windows.Media.SolidColorBrush]::new($shape.fill) }
        $dc.DrawGeometry($paint,$null,[Windows.Media.Geometry]::Parse($shape.d))
    }
    $dc.Pop()
    $dc.Close()
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $offset = $stream.Position
    if ($size -eq 256) {
        $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
        $encoded = [IO.MemoryStream]::new()
        $png.Save($encoded)
        $writer.Write($encoded.ToArray())
        $encoded.Dispose()
    } else {
        # Straight alpha BGRA, bottom up, followed by DWORD-aligned AND rows.
        $raw = [Windows.Media.Imaging.FormatConvertedBitmap]::new($bmp,[Windows.Media.PixelFormats]::Bgra32,$null,0)
        $stride = 4 * $size
        $pixels = [byte[]]::new($stride * $size)
        $raw.CopyPixels($pixels,$stride,0)
        foreach ($field in @(40,$size,($size*2),2097153,0,$pixels.Length,0,0,0,0)) {
            $writer.Write([int]$field)
        }
        for ($y=$size-1; $y -ge 0; $y--) { $writer.Write($pixels,($y*$stride),$stride) }
        $writer.Write([byte[]]::new(4*[Math]::Ceiling($size/32)*$size))
    }
    $end = $stream.Position
    $stream.Position = 6 + 16 * [Array]::IndexOf($sizes,$size)
    $writer.Write([byte]($size%256))
    $writer.Write([byte]($size%256))
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([int]($end-$offset))
    $writer.Write([int]$offset)
    $stream.Position = $end
}
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'LumaBeat.ico'),$stream.ToArray())
$writer.Dispose()
