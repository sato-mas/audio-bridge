param([ValidateRange(0,3)][int]$Number=0)
Add-Type -AssemblyName System.Drawing
$sizes=16,20,24,32,40,48,64,128,256
$suffix=if($Number){"-$Number"}else{''}
if($Number){ $sizes=16,20,24,32,40,48,64 }
$w=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\assets\AudioBridge$suffix.ico"))
try {
 $w.Write([int]65536)
 $w.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count
 foreach($n in $sizes){
  $b=[Drawing.Bitmap]::new($n,$n)
  $g=[Drawing.Graphics]::FromImage($b)
  $g.SmoothingMode='AntiAlias'
  $g.ScaleTransform($n/16,$n/16)
  $brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(0,0),[Drawing.Point]::new(14,16),[Drawing.Color]::FromArgb(0,161,177),[Drawing.Color]::FromArgb(36,55,173))
  $g.FillEllipse($brush,0,0,15,15)
  $pen=[Drawing.Pen]::new([Drawing.Color]::White,1.5)
  $pen.StartCap=$pen.EndCap='Round'
  if($Number){
   # A large numeral and short waveform remain readable at mixer sizes.
   $pen.Width=1.1
   $g.DrawLine($pen,2.2,6.8,2.2,8.2)
   $g.DrawLine($pen,4,5.1,4,9.9)
   $g.DrawLine($pen,5.8,6.2,5.8,8.8)
   $font=[Drawing.Font]::new('Segoe UI',12,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
   $fmt=[Drawing.StringFormat]::new()
   $fmt.Alignment=$fmt.LineAlignment='Center'
   $g.TextRenderingHint='AntiAlias'
   $g.DrawString("$Number",$font,[Drawing.Brushes]::White,[Drawing.PointF]::new(9.9,7.2),$fmt)
   $font.Dispose(); $fmt.Dispose()
  } else {
  $heights=1,3,4.5,2.5,1
  for($i=0;$i -lt 5;$i++){
   $x=2.5+2.5*$i
   $g.DrawLine($pen,[single]$x,[single](7.5-$heights[$i]),[single]$x,[single](7.5+$heights[$i]))
  }
  }
  $m=[IO.MemoryStream]::new()
  $b.Save($m,[Drawing.Imaging.ImageFormat]::Png)
  $w.Write([int](257*($n%256)))
  $w.Write([uint16]1)
  $w.Write([uint16]32)
  $w.Write([int]$m.Length)
  $w.Write([int]$offset)
  $pos=$w.BaseStream.Position
  $w.BaseStream.Position=$offset
  $w.Write($m.ToArray())
  $offset+=$m.Length
  $w.BaseStream.Position=$pos
  $m.Dispose(); $pen.Dispose(); $brush.Dispose(); $g.Dispose(); $b.Dispose()
 }
} finally { $w.Dispose() }
