$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework
$assets = Join-Path $PSScriptRoot '../src/Winimize/Assets'
$art = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText((Join-Path $assets 'Marca.xaml')))
$sizes = 16,20,24,32,40,48,64,96,128,256
$frames = foreach ($size in $sizes) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $context.PushTransform([Windows.Media.ScaleTransform]::new($size/256, $size/256))
    $context.DrawDrawing($art)
    $context.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    [pscustomobject]@{ Size=$size; Data=$stream.ToArray() }
    $stream.Dispose()
}
$buffer = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($buffer)
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$frames.Count)
$offset = 6 + 16*$frames.Count
foreach ($frame in $frames) {
    $side = $frame.Size % 256
    $writer.Write([byte[]]@($side,$side,0,0))
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write($frame.Data.Length)
    $writer.Write([int]$offset)
    $offset += $frame.Data.Length
}
foreach ($frame in $frames) { $writer.Write($frame.Data) }
[IO.File]::WriteAllBytes((Join-Path $assets 'Marca.ico'),$buffer.ToArray())
$writer.Dispose()
[IO.File]::WriteAllBytes((Join-Path $assets 'Winimize.png'),$frames[-1].Data)
