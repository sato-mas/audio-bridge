# Render the README diagram with the same numbered icons as Windows Volume Mixer.
using namespace System.Drawing
using namespace System.Drawing.Drawing2D
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$canvas=[Bitmap]::new(1280,544)
$g=[Graphics]::FromImage($canvas)
$resources=[Collections.Generic.List[IDisposable]]::new()
function New-DiagramPen($color,$width) {
    $pen=[Pen]::new([ColorTranslator]::FromHtml($color),$width)
    $pen.StartCap=$pen.EndCap='Round'
    $resources.Add($pen)
    $pen
}
function Write-DiagramLabel($text,$x,$y,$size,$color,$face='Segoe UI Semibold') {
    $font=[Font]::new($face,$size,[GraphicsUnit]::Pixel)
    $brush=[SolidBrush]::new([ColorTranslator]::FromHtml($color))
    try { $g.DrawString($text,$font,$brush,[PointF]::new($x,$y),$center) }
    finally { $font.Dispose(); $brush.Dispose() }
}
function Draw-DiagramArrow($start,$end,$y) {
    $g.DrawLine($arrow,$start,$y,$end,$y)
    foreach($dy in -12,12){ $g.DrawLine($arrow,$end,$y,($end-14),($y+$dy)) }
}
function Draw-DiagramMonitor($x,$y,$width,$height) {
    $mid=$x+$width/2
    $base=$y+$height
    $g.FillRectangle($screen,$x,$y,$width,$height)
    $g.DrawRectangle($frame,$x,$y,$width,$height)
    $g.DrawLine($stand,$mid,$base,$mid,($base+22))
    $g.DrawLine($stand,($mid-38),($base+22),($mid+38),($base+22))
}
try {
    $g.SmoothingMode='AntiAlias'
    $g.TextRenderingHint='AntiAliasGridFit'
    $center=[StringFormat]::new()
    $center.Alignment=$center.LineAlignment='Center'
    $background=[LinearGradientBrush]::new([Point]::Empty,[Point]::new(1300,545),[Color]::FromArgb(9,21,38),[Color]::FromArgb(22,54,88))
    $screen=[SolidBrush]::new([Color]::FromArgb(15,36,65))
    $resources.Add($center); $resources.Add($background); $resources.Add($screen)
    $g.FillRectangle($background,0,0,1280,544)
    $teal='#5CE7DC'
    $frame=New-DiagramPen '#9DC5E5' 5
    $stand=New-DiagramPen '#9DC5E5' 7
    $arrow=New-DiagramPen $teal 5
    $track=New-DiagramPen '#496583' 8
    $level=New-DiagramPen $teal 8
    $band=New-DiagramPen '#F5FAFF' 10
    $pads=New-DiagramPen $teal 19
    Draw-DiagramMonitor 510 35 435 433
    Write-DiagramLabel 'PC 4' 634 76 27 '#90C4FF'
    Write-DiagramLabel 'Receiver' 771 74 38 White
    $levels=803,691,851
    foreach($i in 1..3) {
        $y=148+134*($i-1)
        Draw-DiagramMonitor 44 ($y-48) 204 92
        Write-DiagramLabel "PC $i" 146 ($y-21) 25 $teal
        Write-DiagramLabel 'Sender' 146 ($y+16) 34 White
        Write-DiagramLabel "UDP $(4999+$i)" 379 ($y-28) 26 White
        Draw-DiagramArrow 252 494 $y
        $icon=[Icon]::new("$PSScriptRoot\..\assets\AudioBridge-$i.ico",64,64)
        try { $g.DrawIcon($icon,[Rectangle]::new(542,($y-30),64,64)) }
        finally { $icon.Dispose() }
        $knob=$levels[$i-1]
        $g.DrawLine($track,633,$y,900,$y)
        $g.DrawLine($level,633,$y,$knob,$y)
        $g.FillEllipse([Brushes]::White,($knob-13),($y-13),26,26)
    }
    Draw-DiagramArrow 949 1061 282
    $g.DrawArc($band,1095,213,104,104,180,180)
    foreach($x in 1095,1199){ $g.DrawLine($band,$x,265,$x,298) }
    foreach($x in 1104,1190){ $g.DrawLine($pads,$x,272,$x,305) }
    Write-DiagramLabel 'All 4 PCs' 1147 355 29 White
    Write-DiagramLabel 'Windows Volume Mixer' 728 518 25 '#9DC5E5'
    $canvas.Save("$PSScriptRoot\..\docs\images\multi-pc.png",[Imaging.ImageFormat]::Png)
} finally {
    foreach($resource in $resources){ $resource.Dispose() }
    $g.Dispose(); $canvas.Dispose()
}
