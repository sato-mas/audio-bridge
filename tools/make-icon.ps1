Add-Type -AssemblyName System.Drawing
$sizes=16,20,24,32,40,48,64,128,256
$w=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\assets\AudioBridge.ico"))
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
  $heights=1,3,4.5,2.5,1
  for($i=0;$i -lt 5;$i++){
   $x=2.5+2.5*$i
   $g.DrawLine($pen,[single]$x,[single](7.5-$heights[$i]),[single]$x,[single](7.5+$heights[$i]))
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
