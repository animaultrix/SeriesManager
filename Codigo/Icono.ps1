# Exporta la marca vectorial de la interfaz a los tamaños del Explorador y la barra de tareas.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
$palette = [Windows.Media.BrushConverter]::new()
function New-LogoFrame([int]$size) {
    $drawing = [Windows.Media.DrawingVisual]::new()
    $ctx = $drawing.RenderOpen()
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new($size/64,$size/64))
    function Add-Layer([string]$color,[string]$geometry) {
        $ctx.DrawGeometry($palette.ConvertFromString($color),$null,[Windows.Media.Geometry]::Parse($geometry))
    }
    Add-Layer '#121B32' 'M16,0 H48 Q64,0 64,16 V48 Q64,64 48,64 H16 Q0,64 0,48 V16 Q0,0 16,0Z'
    Add-Layer '#9B99FF' 'M12,23 V16 Q12,12 16,12 L42,6 Q48,5 49,10 L50,14 Z'
    Add-Layer '#59B8F8' 'M8,32 V23 Q8,20 12,19 L50,12 Q55,11 55,16 V20 Z'
    $mint=[Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#96FFDC'),[Windows.Media.ColorConverter]::ConvertFromString('#22D6AC'),60)
    $ctx.DrawRoundedRectangle($mint,$null,[Windows.Rect]::new(6,23,52,34),7,7)
    Add-Layer '#0D2132' 'M25,31 Q25,28 28,30 L44,39 Q46,40 44,41 L28,51 Q25,52 25,49Z'
    $ctx.Pop()
    $ctx.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($drawing)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $buffer=[IO.MemoryStream]::new()
    $encoder.Save($buffer)
    return ,$buffer.ToArray()
}
$sizes=16,20,24,32,40,48,64,96,128,256
$frames=foreach($size in $sizes){New-LogoFrame $size}
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\App\SeriesManager.ico"))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    for ($i=0;$i -lt $sizes.Count;$i++) {
        $writer.Write([byte]($sizes[$i]%256))
        $writer.Write([byte]($sizes[$i]%256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$frames[$i].Length)
        $writer.Write([int]$offset)
        $offset+=$frames[$i].Length
    }
    foreach($frame in $frames){ $writer.Write([byte[]]$frame) }
} finally { $writer.Dispose() }
[IO.File]::WriteAllBytes("$PSScriptRoot\App\Marca.png",$frames[-1])
